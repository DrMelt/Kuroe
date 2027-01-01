using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.Gitea;

/// <summary>Gitea 工具源：只创建本轮白名单内且已获声明权限的工具函数，所有操作经访问令牌访问 Gitea API。</summary>
/// <param name="client">按访问令牌调用 Gitea API 的客户端。</param>
/// <param name="permissions">已声明的 Gitea 权限；为空表示不按本地权限限制。</param>
public sealed class GiteaToolSource(
    IGiteaApiClient client,
    IReadOnlyDictionary<string, GiteaPermissionLevel>? permissions = null) : ToolSource(Entries(client, permissions))
{
    /// <summary>工具路径与对应操作。</summary>
    private static readonly (ToolPath Path, GiteaOperation Operation)[] Operations =
    [
        (new ToolPath("gitea/read/GetRepository"), GiteaOperation.GetRepository),
        (new ToolPath("gitea/read/ListIssues"), GiteaOperation.ListIssues),
        (new ToolPath("gitea/read/GetIssue"), GiteaOperation.GetIssue),
        (new ToolPath("gitea/read/GetPullRequest"), GiteaOperation.GetPullRequest),
        (new ToolPath("gitea/write/CreateIssue"), GiteaOperation.CreateIssue),
        (new ToolPath("gitea/write/CreateIssueComment"), GiteaOperation.CreateIssueComment),
        (new ToolPath("gitea/write/CreatePullRequest"), GiteaOperation.CreatePullRequest),
        (new ToolPath("gitea/write/CreateCommitStatus"), GiteaOperation.CreateCommitStatus),
    ];

    private static IReadOnlyList<ToolEntry> Entries(
        IGiteaApiClient client,
        IReadOnlyDictionary<string, GiteaPermissionLevel>? permissions)
    {
        IReadOnlyDictionary<string, GiteaPermissionLevel> granted =
            permissions ?? new Dictionary<string, GiteaPermissionLevel>(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. Operations
                .Where(operation => GiteaPermissions.Allows(granted, operation.Operation))
                .Select(operation =>
                {
                    ToolDefinition definition = GiteaToolDefinitions.Definition(operation.Path, operation.Operation);
                    return new ToolEntry(
                        definition,
                        (_, _) => Function(client, definition, operation.Operation));
                }),
        ];
    }

    private static ToolFunction Function(
        IGiteaApiClient client,
        ToolDefinition definition,
        GiteaOperation operation) =>
        ToolFunction.BindAsync(
            definition,
            (arguments, cancellationToken) => CallAsync(client, operation, arguments, cancellationToken));

    private static async ValueTask<ErrorOr<ToolPayload>> CallAsync(
        IGiteaApiClient client,
        GiteaOperation operation,
        ToolCallArguments arguments,
        CancellationToken cancellationToken)
    {
        ErrorOr<GiteaArguments> read = GiteaArguments.Read(operation, arguments);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        if (!GiteaRepository.TryParse($"{read.Value.Owner}/{read.Value.Repository}", out GiteaRepository? repository)
            || repository is null)
        {
            return ToolErrors.Argument("仓库拥有者或仓库名不合法。");
        }

        ErrorOr<GiteaOperationRequest> request = GiteaOperationRequests.Build(operation, repository, read.Value.Fields);
        if (request.IsError)
        {
            return [ToolErrors.Argument(request.FirstError.Description)];
        }

        ErrorOr<GiteaApiResponse> response = await client.SendAsync(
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
            return ToolErrors.Execute("Gitea API 响应不是合法 JSON。");
        }

        return ToolDataJson.Payload(
            new GiteaToolData(
                GiteaOperationRequests.Name(operation),
                repository.FullName,
                response.Value.StatusCode,
                json.Value),
            GiteaToolJson.Default.GiteaToolData);
    }
}

/// <summary>从原始实参读取仓库与操作字段。</summary>
/// <param name="Owner">仓库拥有者。</param>
/// <param name="Repository">仓库名。</param>
/// <param name="Fields">操作字段，键为规范字段名。</param>
internal sealed record GiteaArguments(
    string Owner,
    string Repository,
    IReadOnlyDictionary<string, string> Fields)
{
    private static readonly string[] CommonNames = ["owner", "repository"];

    /// <summary>读取仓库与操作字段，缺少必填字段、出现不支持的参数或取值非法时返回错误。</summary>
    public static ErrorOr<GiteaArguments> Read(GiteaOperation operation, ToolCallArguments arguments)
    {
        IReadOnlyDictionary<string, object?> values = arguments.Values;
        string owner = Find(values, "owner") is { } ownerValue ? TextOf(ownerValue) : string.Empty;
        string repository = Find(values, "repository") is { } repositoryValue ? TextOf(repositoryValue) : string.Empty;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            return ToolErrors.Argument("缺少参数 owner 或 repository。");
        }

        IReadOnlyList<string> allowed = GiteaOperationRequests.FieldNames(operation);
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
                return ToolErrors.Argument($"操作 {GiteaOperationRequests.Name(operation)} 不支持参数 {key}。");
            }

            fields[canonical] = TextOf(value);
        }

        return new GiteaArguments(owner.Trim(), repository.Trim(), fields);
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

/// <summary>Gitea 工具的操作字段说明。</summary>
/// <param name="Name">字段名，与操作字段常量一致。</param>
/// <param name="Type">JSON schema 类型，string 或 integer。</param>
/// <param name="Description">给模型的字段说明。</param>
/// <param name="Required">是否必填。</param>
internal sealed record GiteaFieldSpec(string Name, string Type, string Description, bool Required = false);

/// <summary>Gitea 工具的装载期定义。</summary>
internal static class GiteaToolDefinitions
{
    private static readonly GiteaFieldSpec[] ListIssuesFields =
    [
        new(GiteaFieldNames.State, "string", "Issue 状态，取 open、closed 或 all，缺省 open"),
        new(GiteaFieldNames.Labels, "string", "逗号分隔的标签过滤"),
        new(GiteaFieldNames.Limit, "integer", "每页数量，1 到 50"),
    ];

    private static readonly GiteaFieldSpec[] GetIssueFields =
    [
        new(GiteaFieldNames.Number, "integer", "Issue 编号，正整数", Required: true),
    ];

    private static readonly GiteaFieldSpec[] GetPullRequestFields =
    [
        new(GiteaFieldNames.Number, "integer", "拉取请求编号，正整数", Required: true),
    ];

    private static readonly GiteaFieldSpec[] CreateIssueFields =
    [
        new(GiteaFieldNames.Title, "string", "Issue 标题", Required: true),
        new(GiteaFieldNames.Body, "string", "Issue 正文"),
    ];

    private static readonly GiteaFieldSpec[] CreateIssueCommentFields =
    [
        new(GiteaFieldNames.Number, "integer", "Issue 或拉取请求编号，正整数", Required: true),
        new(GiteaFieldNames.Body, "string", "评论正文", Required: true),
    ];

    private static readonly GiteaFieldSpec[] CreatePullRequestFields =
    [
        new(GiteaFieldNames.Head, "string", "拉取请求源分支", Required: true),
        new(GiteaFieldNames.Base, "string", "拉取请求目标分支", Required: true),
        new(GiteaFieldNames.Title, "string", "拉取请求标题", Required: true),
        new(GiteaFieldNames.Body, "string", "拉取请求正文"),
    ];

    private static readonly GiteaFieldSpec[] CreateCommitStatusFields =
    [
        new(GiteaFieldNames.Sha, "string", "提交 SHA，7 到 64 位十六进制", Required: true),
        new(GiteaFieldNames.Status, "string", "状态，取 pending、success、error、failure、warning 或 skipped", Required: true),
        new(GiteaFieldNames.Context, "string", "状态上下文名"),
        new(GiteaFieldNames.Description, "string", "状态说明"),
        new(GiteaFieldNames.TargetUrl, "string", "状态详情页地址"),
    ];

    /// <summary>按工具路径与操作取得定义。输入 schema 含通用参数与操作字段，调用时按同一规则校验。</summary>
    public static ToolDefinition Definition(ToolPath path, GiteaOperation operation) =>
        ToolDefinition.WithData(
            path,
            Description(operation),
            InputSchema(operation),
            GiteaToolJson.Default.GiteaToolData);

    /// <summary>操作允许的字段说明，供 schema 与参数校验共用。</summary>
    internal static IReadOnlyList<GiteaFieldSpec> Fields(GiteaOperation operation) => operation switch
    {
        GiteaOperation.GetRepository => [],
        GiteaOperation.ListIssues => ListIssuesFields,
        GiteaOperation.GetIssue => GetIssueFields,
        GiteaOperation.GetPullRequest => GetPullRequestFields,
        GiteaOperation.CreateIssue => CreateIssueFields,
        GiteaOperation.CreateIssueComment => CreateIssueCommentFields,
        GiteaOperation.CreatePullRequest => CreatePullRequestFields,
        GiteaOperation.CreateCommitStatus => CreateCommitStatusFields,
        _ => throw new InvalidOperationException($"未知的 Gitea 操作 {operation}。"),
    };

    private static string Description(GiteaOperation operation) => operation switch
    {
        GiteaOperation.GetRepository => "读取 Gitea 仓库信息。",
        GiteaOperation.ListIssues => "列出 Gitea 仓库的 Issue，可按 state、labels 与 limit 筛选。",
        GiteaOperation.GetIssue => "读取 Gitea 仓库内单个 Issue，需要 number。",
        GiteaOperation.GetPullRequest => "读取 Gitea 拉取请求详情，需要 number。",
        GiteaOperation.CreateIssue => "在 Gitea 仓库创建 Issue，需要 title，可选 body。",
        GiteaOperation.CreateIssueComment => "在 Gitea Issue 或拉取请求上创建评论，需要 number 与 body。",
        GiteaOperation.CreatePullRequest => "在 Gitea 仓库创建拉取请求，需要 head、base 与 title，可选 body。",
        GiteaOperation.CreateCommitStatus => "在 Gitea 仓库的提交上创建状态，需要 sha 与 status，可选 context、description、targetUrl。",
        _ => "Gitea 操作。",
    };

    private static ToolInputSchema InputSchema(GiteaOperation operation) => BuildSchema(operation);

    private static ToolInputSchema BuildSchema(GiteaOperation operation)
    {
        IReadOnlyList<GiteaFieldSpec> fields = Fields(operation);
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            WriteProperty(writer, "owner", "string", "仓库拥有者");
            WriteProperty(writer, "repository", "string", "仓库名");
            foreach (GiteaFieldSpec field in fields)
            {
                WriteProperty(writer, field.Name, field.Type, field.Description);
            }

            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("owner");
            writer.WriteStringValue("repository");
            foreach (GiteaFieldSpec field in fields.Where(field => field.Required))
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
