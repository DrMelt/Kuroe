using System.Globalization;
using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.GitHub;

/// <summary>GitHub App 工具源：只创建本轮白名单内且已获声明权限的工具函数，所有操作经安装身份访问 GitHub API。</summary>
/// <param name="client">按安装身份调用 GitHub API 的客户端。</param>
/// <param name="permissions">已声明的 GitHub App 权限；为空表示不按本地权限限制。</param>
public sealed class GitHubToolSource(
    IGitHubApiClient client,
    IReadOnlyDictionary<string, GitHubPermissionLevel>? permissions = null) : ToolSource(Entries(client, permissions))
{
    /// <summary>工具路径与对应操作。</summary>
    private static readonly (ToolPath Path, GitHubOperation Operation)[] Operations =
    [
        (new ToolPath("github/read/GetRepository"), GitHubOperation.GetRepository),
        (new ToolPath("github/read/ListIssues"), GitHubOperation.ListIssues),
        (new ToolPath("github/read/GetPullRequest"), GitHubOperation.GetPullRequest),
        (new ToolPath("github/write/CreateIssue"), GitHubOperation.CreateIssue),
        (new ToolPath("github/write/CreateIssueComment"), GitHubOperation.CreateIssueComment),
        (new ToolPath("github/write/CreateCheckRun"), GitHubOperation.CreateCheckRun),
    ];

    private static IReadOnlyList<ToolEntry> Entries(
        IGitHubApiClient client,
        IReadOnlyDictionary<string, GitHubPermissionLevel>? permissions)
    {
        IReadOnlyDictionary<string, GitHubPermissionLevel> granted =
            permissions ?? new Dictionary<string, GitHubPermissionLevel>(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. Operations
                .Where(operation => GitHubPermissions.Allows(granted, operation.Operation))
                .Select(operation =>
                {
                    ToolDefinition definition = GitHubToolDefinitions.Definition(operation.Path, operation.Operation);
                    return new ToolEntry(
                        definition,
                        (_, _) => Function(client, definition, operation.Operation));
                }),
        ];
    }

    private static ToolFunction Function(
        IGitHubApiClient client,
        ToolDefinition definition,
        GitHubOperation operation) =>
        ToolFunction.BindAsync(
            definition,
            (arguments, cancellationToken) => CallAsync(client, operation, arguments, cancellationToken));

    private static async ValueTask<ErrorOr<ToolPayload>> CallAsync(
        IGitHubApiClient client,
        GitHubOperation operation,
        ToolCallArguments arguments,
        CancellationToken cancellationToken)
    {
        ErrorOr<GitHubArguments> read = GitHubArguments.Read(operation, arguments);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        if (!GitHubRepository.TryParse($"{read.Value.Owner}/{read.Value.Repository}", out GitHubRepository? repository)
            || repository is null)
        {
            return ToolErrors.Argument("仓库拥有者或仓库名不合法。");
        }

        ErrorOr<GitHubOperationRequest> request = GitHubOperationRequests.Build(operation, repository, read.Value.Fields);
        if (request.IsError)
        {
            return [ToolErrors.Argument(request.FirstError.Description)];
        }

        ErrorOr<GitHubApiResponse> response = await client.SendAsync(
            new GitHubInstallation(read.Value.InstallationId),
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
            return ToolErrors.Execute("GitHub API 响应不是合法 JSON。");
        }

        return ToolDataJson.Payload(
            new GitHubToolData(
                GitHubOperationRequests.Name(operation),
                repository.FullName,
                response.Value.StatusCode,
                json.Value),
            GitHubToolJson.Default.GitHubToolData);
    }
}

/// <summary>从原始实参读取仓库、安装标识与操作字段。</summary>
/// <param name="Owner">仓库拥有者。</param>
/// <param name="Repository">仓库名。</param>
/// <param name="InstallationId">安装标识。</param>
/// <param name="Fields">操作字段，键为规范字段名。</param>
internal sealed record GitHubArguments(
    string Owner,
    string Repository,
    long? InstallationId,
    IReadOnlyDictionary<string, string> Fields)
{
    private static readonly string[] CommonNames = ["owner", "repository", "installationId"];

    /// <summary>读取仓库与操作字段，缺少必填字段、出现不支持的参数或取值非法时返回错误。</summary>
    public static ErrorOr<GitHubArguments> Read(GitHubOperation operation, ToolCallArguments arguments)
    {
        IReadOnlyDictionary<string, object?> values = arguments.Values;
        string owner = Find(values, "owner") is { } ownerValue ? TextOf(ownerValue) : string.Empty;
        string repository = Find(values, "repository") is { } repositoryValue ? TextOf(repositoryValue) : string.Empty;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            return ToolErrors.Argument("缺少参数 owner 或 repository。");
        }

        string? installationText = Find(values, "installationId") is { } raw ? TextOf(raw) : null;
        long? installation = null;
        if (installationText is not null)
        {
            if (!long.TryParse(installationText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed)
                || parsed <= 0)
            {
                return ToolErrors.Argument("installationId 必须是正整数。");
            }

            installation = parsed;
        }

        IReadOnlyList<string> allowed = GitHubOperationRequests.FieldNames(operation);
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
                return ToolErrors.Argument($"操作 {GitHubOperationRequests.Name(operation)} 不支持参数 {key}。");
            }

            fields[canonical] = TextOf(value);
        }

        return new GitHubArguments(owner.Trim(), repository.Trim(), installation, fields);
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

/// <summary>GitHub 工具的操作字段说明。</summary>
/// <param name="Name">字段名，与操作字段常量一致。</param>
/// <param name="Type">JSON schema 类型，string 或 integer。</param>
/// <param name="Description">给模型的字段说明。</param>
/// <param name="Required">是否必填。</param>
internal sealed record GitHubFieldSpec(string Name, string Type, string Description, bool Required = false);

/// <summary>GitHub 工具的装载期定义。</summary>
internal static class GitHubToolDefinitions
{
    private static readonly GitHubFieldSpec[] ListIssuesFields =
    [
        new(GitHubFieldNames.State, "string", "Issue 状态，取 open、closed 或 all，缺省 open"),
        new(GitHubFieldNames.Labels, "string", "逗号分隔的标签过滤"),
        new(GitHubFieldNames.PerPage, "integer", "每页数量，1 到 100"),
    ];

    private static readonly GitHubFieldSpec[] CreateIssueFields =
    [
        new(GitHubFieldNames.Title, "string", "Issue 标题", Required: true),
        new(GitHubFieldNames.Body, "string", "Issue 正文"),
    ];

    private static readonly GitHubFieldSpec[] CreateIssueCommentFields =
    [
        new(GitHubFieldNames.Number, "integer", "Issue 或拉取请求编号，正整数", Required: true),
        new(GitHubFieldNames.Body, "string", "评论正文", Required: true),
    ];

    private static readonly GitHubFieldSpec[] CreateCheckRunFields =
    [
        new(GitHubFieldNames.Name, "string", "Check Run 名称", Required: true),
        new(GitHubFieldNames.HeadSha, "string", "关联提交 SHA", Required: true),
        new(GitHubFieldNames.Status, "string", "状态，取 queued、in_progress 或 completed，缺省 queued"),
        new(GitHubFieldNames.Conclusion, "string", "结论，取 success、failure、neutral、cancelled、skipped、stale、timed_out 或 action_required；status 为 completed 时必填，其他状态不能给出"),
        new(GitHubFieldNames.DetailsUrl, "string", "详情页地址"),
        new(GitHubFieldNames.OutputTitle, "string", "检查输出标题"),
        new(GitHubFieldNames.OutputSummary, "string", "检查输出摘要"),
    ];

    /// <summary>按工具路径与操作取得定义。输入 schema 含通用参数与操作字段，调用时按同一规则校验。</summary>
    public static ToolDefinition Definition(ToolPath path, GitHubOperation operation) =>
        ToolDefinition.WithData(
            path,
            Description(operation),
            InputSchema(operation),
            GitHubToolJson.Default.GitHubToolData);

    /// <summary>操作允许的字段说明，供 schema 与参数校验共用。</summary>
    internal static IReadOnlyList<GitHubFieldSpec> Fields(GitHubOperation operation) => operation switch
    {
        GitHubOperation.GetRepository => [],
        GitHubOperation.ListIssues => ListIssuesFields,
        GitHubOperation.GetPullRequest =>
        [
            new(GitHubFieldNames.Number, "integer", "拉取请求编号，正整数", Required: true),
        ],
        GitHubOperation.CreateIssue => CreateIssueFields,
        GitHubOperation.CreateIssueComment => CreateIssueCommentFields,
        GitHubOperation.CreateCheckRun => CreateCheckRunFields,
        _ => throw new InvalidOperationException($"未知的 GitHub 操作 {operation}。"),
    };

    private static string Description(GitHubOperation operation) => operation switch
    {
        GitHubOperation.GetRepository => "读取 GitHub 仓库信息。",
        GitHubOperation.ListIssues => "列出 GitHub 仓库的 Issue，可按 state、labels 与 perPage 筛选。",
        GitHubOperation.GetPullRequest => "读取 GitHub 拉取请求详情，需要 number。",
        GitHubOperation.CreateIssue => "在 GitHub 仓库创建 Issue，需要 title，可选 body。",
        GitHubOperation.CreateIssueComment => "在 GitHub Issue 或拉取请求上创建评论，需要 number 与 body。",
        GitHubOperation.CreateCheckRun => "在 GitHub 仓库的提交上创建 Check Run，需要 name 与 headSha，可选 status、conclusion、detailsUrl、outputTitle、outputSummary；status 为 completed 时必须给出 conclusion，其他状态不能给出 conclusion。",
        _ => "GitHub 操作。",
    };

    private static ToolInputSchema InputSchema(GitHubOperation operation) => BuildSchema(operation);

    private static ToolInputSchema BuildSchema(GitHubOperation operation)
    {
        IReadOnlyList<GitHubFieldSpec> fields = Fields(operation);
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            WriteProperty(writer, "owner", "string", "仓库拥有者");
            WriteProperty(writer, "repository", "string", "仓库名");
            WriteProperty(writer, "installationId", "integer", "GitHub App 安装标识，省略时使用配置默认安装");
            foreach (GitHubFieldSpec field in fields)
            {
                WriteProperty(writer, field.Name, field.Type, field.Description);
            }

            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("owner");
            writer.WriteStringValue("repository");
            foreach (GitHubFieldSpec field in fields.Where(field => field.Required))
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
