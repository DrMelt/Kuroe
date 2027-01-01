using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.Forgejo;

/// <summary>Forgejo 工具源：只创建本轮白名单内且已获声明权限的工具函数，所有操作经访问令牌访问 Forgejo API。</summary>
/// <param name="client">按访问令牌调用 Forgejo API 的客户端。</param>
/// <param name="permissions">已声明的 Forgejo 权限；为空表示不按本地权限限制。</param>
public sealed class ForgejoToolSource(
    IForgejoApiClient client,
    IReadOnlyDictionary<string, ForgejoPermissionLevel>? permissions = null) : ToolSource(Entries(client, permissions))
{
    /// <summary>工具路径与对应操作。</summary>
    private static readonly (ToolPath Path, ForgejoOperation Operation)[] Operations =
    [
        (new ToolPath("forgejo/read/GetRepository"), ForgejoOperation.GetRepository),
        (new ToolPath("forgejo/read/ListIssues"), ForgejoOperation.ListIssues),
        (new ToolPath("forgejo/read/GetIssue"), ForgejoOperation.GetIssue),
        (new ToolPath("forgejo/read/GetPullRequest"), ForgejoOperation.GetPullRequest),
        (new ToolPath("forgejo/write/CreateIssue"), ForgejoOperation.CreateIssue),
        (new ToolPath("forgejo/write/CreateIssueComment"), ForgejoOperation.CreateIssueComment),
        (new ToolPath("forgejo/write/CreatePullRequest"), ForgejoOperation.CreatePullRequest),
        (new ToolPath("forgejo/write/CreateCommitStatus"), ForgejoOperation.CreateCommitStatus),
    ];

    private static IReadOnlyList<ToolEntry> Entries(
        IForgejoApiClient client,
        IReadOnlyDictionary<string, ForgejoPermissionLevel>? permissions)
    {
        IReadOnlyDictionary<string, ForgejoPermissionLevel> granted =
            permissions ?? new Dictionary<string, ForgejoPermissionLevel>(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. Operations
                .Where(operation => ForgejoPermissions.Allows(granted, operation.Operation))
                .Select(operation =>
                {
                    ToolDefinition definition = ForgejoToolDefinitions.Definition(operation.Path, operation.Operation);
                    return new ToolEntry(
                        definition,
                        (_, _) => Function(client, definition, operation.Operation));
                }),
        ];
    }

    private static ToolFunction Function(
        IForgejoApiClient client,
        ToolDefinition definition,
        ForgejoOperation operation) =>
        ToolFunction.BindAsync(
            definition,
            (arguments, cancellationToken) => CallAsync(client, operation, arguments, cancellationToken));

    private static async ValueTask<ErrorOr<ToolPayload>> CallAsync(
        IForgejoApiClient client,
        ForgejoOperation operation,
        ToolCallArguments arguments,
        CancellationToken cancellationToken)
    {
        ErrorOr<ForgejoArguments> read = ForgejoArguments.Read(operation, arguments);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        if (!ForgejoRepository.TryParse($"{read.Value.Owner}/{read.Value.Repository}", out ForgejoRepository? repository)
            || repository is null)
        {
            return ToolErrors.Argument("仓库拥有者或仓库名不合法。");
        }

        ErrorOr<ForgejoOperationRequest> request = ForgejoOperationRequests.Build(operation, repository, read.Value.Fields);
        if (request.IsError)
        {
            return [ToolErrors.Argument(request.FirstError.Description)];
        }

        ErrorOr<ForgejoApiResponse> response = await client.SendAsync(
            request.Value.Method,
            request.Value.Path,
            request.Value.Body,
            cancellationToken).ConfigureAwait(false);
        if (response.IsError)
        {
            return [ToolErrors.Execute(response.FirstError.Description)];
        }

        JsonElement? json = response.Value.TryJson();
        if (json is null)
        {
            return ToolErrors.Execute("Forgejo API 响应不是合法 JSON。");
        }

        return ToolDataJson.Payload(
            new ForgejoToolData(
                ForgejoOperationRequests.Name(operation),
                repository.FullName,
                response.Value.StatusCode,
                json.Value),
            ForgejoToolJson.Default.ForgejoToolData);
    }
}

/// <summary>从原始实参读取仓库与操作字段。</summary>
/// <param name="Owner">仓库拥有者。</param>
/// <param name="Repository">仓库名。</param>
/// <param name="Fields">操作字段，键为规范字段名。</param>
internal sealed record ForgejoArguments(
    string Owner,
    string Repository,
    IReadOnlyDictionary<string, string> Fields)
{
    private static readonly string[] CommonNames = ["owner", "repository"];

    /// <summary>读取仓库与操作字段，缺少必填字段、出现不支持的参数或取值非法时返回错误。</summary>
    public static ErrorOr<ForgejoArguments> Read(ForgejoOperation operation, ToolCallArguments arguments)
    {
        IReadOnlyDictionary<string, object?> values = arguments.Values;
        string owner = Find(values, "owner") is { } ownerValue ? TextOf(ownerValue) : string.Empty;
        string repository = Find(values, "repository") is { } repositoryValue ? TextOf(repositoryValue) : string.Empty;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            return ToolErrors.Argument("缺少参数 owner 或 repository。");
        }

        IReadOnlyList<string> allowed = ForgejoOperationRequests.FieldNames(operation);
        Dictionary<string, string> fields = new(StringComparer.Ordinal);
        foreach ((string key, object? value) in values)
        {
            if (value is null || CommonNames.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            string? canonical = allowed.FirstOrDefault(name => string.Equals(name, key, StringComparison.OrdinalIgnoreCase));
            if (canonical is null)
            {
                return ToolErrors.Argument($"操作 {ForgejoOperationRequests.Name(operation)} 不支持参数 {key}。");
            }

            fields[canonical] = TextOf(value);
        }

        return new ForgejoArguments(owner.Trim(), repository.Trim(), fields);
    }

    private static object? Find(IReadOnlyDictionary<string, object?> values, string name)
    {
        foreach ((string key, object? value) in values)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private static string TextOf(object value) =>
        value is JsonElement element
            ? element.ValueKind == JsonValueKind.String
                ? element.GetString() ?? string.Empty
                : element.GetRawText()
            : value.ToString() ?? string.Empty;
}

/// <summary>Forgejo 工具的操作字段说明。</summary>
/// <param name="Name">字段名，与操作字段常量一致。</param>
/// <param name="Type">JSON schema 类型，string 或 integer。</param>
/// <param name="Description">给模型的字段说明。</param>
/// <param name="Required">是否必填。</param>
internal sealed record ForgejoFieldSpec(string Name, string Type, string Description, bool Required = false);

/// <summary>Forgejo 工具的装载期定义。</summary>
internal static class ForgejoToolDefinitions
{
    private static readonly ForgejoFieldSpec[] ListIssuesFields =
    [
        new(ForgejoFieldNames.State, "string", "Issue 状态，取 open、closed 或 all，缺省 open"),
        new(ForgejoFieldNames.Labels, "string", "逗号分隔的标签过滤"),
        new(ForgejoFieldNames.Limit, "integer", "每页数量，1 到 50"),
    ];

    private static readonly ForgejoFieldSpec[] GetIssueFields =
    [
        new(ForgejoFieldNames.Number, "integer", "Issue 编号，正整数", Required: true),
    ];

    private static readonly ForgejoFieldSpec[] GetPullRequestFields =
    [
        new(ForgejoFieldNames.Number, "integer", "拉取请求编号，正整数", Required: true),
    ];

    private static readonly ForgejoFieldSpec[] CreateIssueFields =
    [
        new(ForgejoFieldNames.Title, "string", "Issue 标题", Required: true),
        new(ForgejoFieldNames.Body, "string", "Issue 正文"),
    ];

    private static readonly ForgejoFieldSpec[] CreateIssueCommentFields =
    [
        new(ForgejoFieldNames.Number, "integer", "Issue 或拉取请求编号，正整数", Required: true),
        new(ForgejoFieldNames.Body, "string", "评论正文", Required: true),
    ];

    private static readonly ForgejoFieldSpec[] CreatePullRequestFields =
    [
        new(ForgejoFieldNames.Head, "string", "拉取请求源分支", Required: true),
        new(ForgejoFieldNames.Base, "string", "拉取请求目标分支", Required: true),
        new(ForgejoFieldNames.Title, "string", "拉取请求标题", Required: true),
        new(ForgejoFieldNames.Body, "string", "拉取请求正文"),
    ];

    private static readonly ForgejoFieldSpec[] CreateCommitStatusFields =
    [
        new(ForgejoFieldNames.Sha, "string", "提交 SHA，7 到 64 位十六进制", Required: true),
        new(ForgejoFieldNames.Status, "string", "状态，取 pending、success、error、failure、warning 或 skipped", Required: true),
        new(ForgejoFieldNames.Context, "string", "状态上下文名"),
        new(ForgejoFieldNames.Description, "string", "状态说明"),
        new(ForgejoFieldNames.TargetUrl, "string", "状态详情页地址"),
    ];

    /// <summary>按工具路径与操作取得定义。输入 schema 含通用参数与操作字段，调用时按同一规则校验。</summary>
    public static ToolDefinition Definition(ToolPath path, ForgejoOperation operation) =>
        ToolDefinition.WithData(
            path,
            Description(operation),
            InputSchema(operation),
            ForgejoToolJson.Default.ForgejoToolData);

    /// <summary>操作允许的字段说明，供 schema 与参数校验共用。</summary>
    internal static IReadOnlyList<ForgejoFieldSpec> Fields(ForgejoOperation operation) => operation switch
    {
        ForgejoOperation.GetRepository => [],
        ForgejoOperation.ListIssues => ListIssuesFields,
        ForgejoOperation.GetIssue => GetIssueFields,
        ForgejoOperation.GetPullRequest => GetPullRequestFields,
        ForgejoOperation.CreateIssue => CreateIssueFields,
        ForgejoOperation.CreateIssueComment => CreateIssueCommentFields,
        ForgejoOperation.CreatePullRequest => CreatePullRequestFields,
        ForgejoOperation.CreateCommitStatus => CreateCommitStatusFields,
        _ => throw new InvalidOperationException($"未知的 Forgejo 操作 {operation}。"),
    };

    private static string Description(ForgejoOperation operation) => operation switch
    {
        ForgejoOperation.GetRepository => "读取 Forgejo 仓库信息。",
        ForgejoOperation.ListIssues => "列出 Forgejo 仓库的 Issue，可按 state、labels 与 limit 筛选。",
        ForgejoOperation.GetIssue => "读取 Forgejo 仓库内单个 Issue，需要 number。",
        ForgejoOperation.GetPullRequest => "读取 Forgejo 拉取请求详情，需要 number。",
        ForgejoOperation.CreateIssue => "在 Forgejo 仓库创建 Issue，需要 title，可选 body。",
        ForgejoOperation.CreateIssueComment => "在 Forgejo Issue 或拉取请求上创建评论，需要 number 与 body。",
        ForgejoOperation.CreatePullRequest => "在 Forgejo 仓库创建拉取请求，需要 head、base 与 title，可选 body。",
        ForgejoOperation.CreateCommitStatus => "在 Forgejo 仓库的提交上创建状态，需要 sha 与 status，可选 context、description、targetUrl。",
        _ => "Forgejo 操作。",
    };

    private static ToolInputSchema InputSchema(ForgejoOperation operation) => BuildSchema(operation);

    private static ToolInputSchema BuildSchema(ForgejoOperation operation)
    {
        IReadOnlyList<ForgejoFieldSpec> fields = Fields(operation);
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            WriteProperty(writer, "owner", "string", "仓库拥有者");
            WriteProperty(writer, "repository", "string", "仓库名");
            foreach (ForgejoFieldSpec field in fields)
            {
                WriteProperty(writer, field.Name, field.Type, field.Description);
            }

            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("owner");
            writer.WriteStringValue("repository");
            foreach (ForgejoFieldSpec field in fields.Where(field => field.Required))
            {
                writer.WriteStringValue(field.Name);
            }

            writer.WriteEndArray();
            writer.WriteBoolean("additionalProperties", false);
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return ToolInputSchema.FromJson(document.RootElement);
    }

    private static void WriteProperty(Utf8JsonWriter writer, string name, string type, string description)
    {
        writer.WriteStartObject(name);
        writer.WriteString("type", type);
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }
}
