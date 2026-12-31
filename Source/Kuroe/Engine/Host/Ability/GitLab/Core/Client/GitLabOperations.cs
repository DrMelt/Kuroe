using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.GitLab.Client;

/// <summary>GitLab 支持的操作。</summary>
public enum GitLabOperation
{
    /// <summary>读取项目信息。</summary>
    GetProject,

    /// <summary>列出 Issue。</summary>
    ListIssues,

    /// <summary>读取单个 Issue。</summary>
    GetIssue,

    /// <summary>创建 Issue。</summary>
    CreateIssue,

    /// <summary>在 Issue 上创建评论。</summary>
    CreateIssueNote,

    /// <summary>读取合并请求。</summary>
    GetMergeRequest,

    /// <summary>创建合并请求。</summary>
    CreateMergeRequest,
}

/// <summary>操作字段名常量。</summary>
public static class GitLabFieldNames
{
    /// <summary>Issue 状态过滤。</summary>
    public const string State = "state";

    /// <summary>标签过滤。</summary>
    public const string Labels = "labels";

    /// <summary>每页数量。</summary>
    public const string PerPage = "perPage";

    /// <summary>Issue 编号，项目内唯一。</summary>
    public const string IssueIid = "issueIid";

    /// <summary>合并请求编号，项目内唯一。</summary>
    public const string MergeRequestIid = "mergeRequestIid";

    /// <summary>Issue 或合并请求标题。</summary>
    public const string Title = "title";

    /// <summary>Issue 或合并请求描述。</summary>
    public const string Description = "description";

    /// <summary>评论正文。</summary>
    public const string Body = "body";

    /// <summary>合并请求源分支。</summary>
    public const string SourceBranch = "sourceBranch";

    /// <summary>合并请求目标分支。</summary>
    public const string TargetBranch = "targetBranch";
}

/// <summary>一次 GitLab 操作的请求构造结果。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record GitLabOperationRequest(string Method, string Path, string? Body = null);

/// <summary>按操作名与字段值构造 GitLab API 请求，供工具与节点共用。</summary>
public static class GitLabOperationRequests
{
    private static readonly string[] IssueStates = ["opened", "closed", "all"];

    /// <summary>按文本名解析操作，名字不区分大小写。</summary>
    public static bool TryParse(string? text, out GitLabOperation operation)
    {
        operation = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (GitLabOperation candidate in Enum.GetValues<GitLabOperation>())
        {
            if (string.Equals(candidate.ToString(), text.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                operation = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>操作名。</summary>
    public static string Name(GitLabOperation operation) => operation.ToString();

    /// <summary>操作允许的字段名。</summary>
    public static IReadOnlyList<string> FieldNames(GitLabOperation operation) => operation switch
    {
        GitLabOperation.GetProject => [],
        GitLabOperation.ListIssues => [GitLabFieldNames.State, GitLabFieldNames.Labels, GitLabFieldNames.PerPage],
        GitLabOperation.GetIssue => [GitLabFieldNames.IssueIid],
        GitLabOperation.CreateIssue => [GitLabFieldNames.Title, GitLabFieldNames.Description],
        GitLabOperation.CreateIssueNote => [GitLabFieldNames.IssueIid, GitLabFieldNames.Body],
        GitLabOperation.GetMergeRequest => [GitLabFieldNames.MergeRequestIid],
        GitLabOperation.CreateMergeRequest =>
        [
            GitLabFieldNames.SourceBranch,
            GitLabFieldNames.TargetBranch,
            GitLabFieldNames.Title,
            GitLabFieldNames.Description,
        ],
        _ => throw new InvalidOperationException($"未知的 GitLab 操作 {operation}。"),
    };

    /// <summary>按操作与字段构造请求。字段值来自端口或工具实参，不合法时返回错误。</summary>
    public static ErrorOr<GitLabOperationRequest> Build(
        GitLabOperation operation,
        GitLabProject project,
        IReadOnlyDictionary<string, string> fields)
    {
        if (ValidateFields(operation, fields) is { } invalid)
        {
            return invalid;
        }

        string projectPath = Uri.EscapeDataString(project.FullPath);
        string prefix = $"/projects/{projectPath}";
        try
        {
            return operation switch
            {
                GitLabOperation.GetProject => new GitLabOperationRequest("GET", prefix),
                GitLabOperation.ListIssues => ListIssues(prefix, fields),
                GitLabOperation.GetIssue => GetIssue(prefix, fields),
                GitLabOperation.CreateIssue => CreateIssue(prefix, fields),
                GitLabOperation.CreateIssueNote => CreateIssueNote(prefix, fields),
                GitLabOperation.GetMergeRequest => GetMergeRequest(prefix, fields),
                GitLabOperation.CreateMergeRequest => CreateMergeRequest(prefix, fields),
                _ => throw new InvalidOperationException($"未知的 GitLab 操作 {operation}。"),
            };
        }
        catch (JsonException ex)
        {
            return GitLabErrors.InvalidOperation($"请求正文序列化失败：{ex.Message}");
        }
    }

    /// <summary>校验操作字段：字段名属于该操作，必填字段齐全，取值合法。
    /// allowPlaceholders 为真时跳过含 {变量} 占位符字段的取值校验，供流程装载期使用。</summary>
    public static Error? ValidateFields(
        GitLabOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders = false)
    {
        IReadOnlyList<string> allowed = FieldNames(operation);
        foreach (string field in fields.Keys)
        {
            if (!allowed.Contains(field, StringComparer.Ordinal))
            {
                return GitLabErrors.InvalidOperation($"GitLab 操作 {Name(operation)} 不支持字段 {field}。");
            }
        }

        if (MissingField(operation, fields, allowPlaceholders) is { } missing)
        {
            return missing;
        }

        if (fields.TryGetValue(GitLabFieldNames.State, out string? state)
            && !HasPlaceholder(fields, GitLabFieldNames.State, allowPlaceholders)
            && !IssueStates.Contains(state, StringComparer.OrdinalIgnoreCase))
        {
            return GitLabErrors.InvalidOperation($"状态 {state} 只能是 {string.Join("、", IssueStates)}。");
        }

        if (fields.TryGetValue(GitLabFieldNames.PerPage, out string? perPage)
            && !HasPlaceholder(fields, GitLabFieldNames.PerPage, allowPlaceholders)
            && (!int.TryParse(perPage, out int count) || count is < 1 or > 100))
        {
            return GitLabErrors.InvalidOperation("perPage 必须是 1 到 100 之间的整数。");
        }

        if (fields.ContainsKey(GitLabFieldNames.IssueIid)
            && !HasPlaceholder(fields, GitLabFieldNames.IssueIid, allowPlaceholders)
            && PositiveNumber(fields, GitLabFieldNames.IssueIid) is null)
        {
            return GitLabErrors.InvalidOperation("issueIid 必须是正整数。");
        }

        if (fields.ContainsKey(GitLabFieldNames.MergeRequestIid)
            && !HasPlaceholder(fields, GitLabFieldNames.MergeRequestIid, allowPlaceholders)
            && PositiveNumber(fields, GitLabFieldNames.MergeRequestIid) is null)
        {
            return GitLabErrors.InvalidOperation("mergeRequestIid 必须是正整数。");
        }

        return null;
    }

    private static Error? MissingField(
        GitLabOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders)
    {
        bool Missing(string name) => Required(fields, name) is null && !HasPlaceholder(fields, name, allowPlaceholders);
        return operation switch
        {
            GitLabOperation.GetIssue when Missing(GitLabFieldNames.IssueIid) =>
                GitLabErrors.InvalidOperation("GetIssue 缺少合法的 issueIid。"),
            GitLabOperation.CreateIssue when Missing(GitLabFieldNames.Title) =>
                GitLabErrors.InvalidOperation("CreateIssue 缺少 title。"),
            GitLabOperation.CreateIssueNote when Missing(GitLabFieldNames.IssueIid) =>
                GitLabErrors.InvalidOperation("CreateIssueNote 缺少合法的 issueIid。"),
            GitLabOperation.CreateIssueNote when Missing(GitLabFieldNames.Body) =>
                GitLabErrors.InvalidOperation("CreateIssueNote 缺少 body。"),
            GitLabOperation.GetMergeRequest when Missing(GitLabFieldNames.MergeRequestIid) =>
                GitLabErrors.InvalidOperation("GetMergeRequest 缺少合法的 mergeRequestIid。"),
            GitLabOperation.CreateMergeRequest when Missing(GitLabFieldNames.SourceBranch) =>
                GitLabErrors.InvalidOperation("CreateMergeRequest 缺少 sourceBranch。"),
            GitLabOperation.CreateMergeRequest when Missing(GitLabFieldNames.TargetBranch) =>
                GitLabErrors.InvalidOperation("CreateMergeRequest 缺少 targetBranch。"),
            GitLabOperation.CreateMergeRequest when Missing(GitLabFieldNames.Title) =>
                GitLabErrors.InvalidOperation("CreateMergeRequest 缺少 title。"),
            _ => null,
        };
    }

    private static bool HasPlaceholder(
        IReadOnlyDictionary<string, string> fields,
        string name,
        bool allowPlaceholders) =>
        allowPlaceholders
        && fields.TryGetValue(name, out string? value)
        && PathTemplate.Placeholders(value).Count > 0;

    private static ErrorOr<GitLabOperationRequest> ListIssues(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        new GitLabOperationRequest("GET", $"{prefix}/issues{BuildIssueQuery(fields)}");

    private static string BuildIssueQuery(IReadOnlyDictionary<string, string> fields)
    {
        List<string> query = [];
        string state = Field(fields, GitLabFieldNames.State) ?? "opened";
        query.Add($"state={state.ToLowerInvariant()}");
        if (Field(fields, GitLabFieldNames.Labels) is { Length: > 0 } labels)
        {
            query.Add($"labels={Uri.EscapeDataString(labels)}");
        }

        if (Field(fields, GitLabFieldNames.PerPage) is { Length: > 0 } perPage
            && int.TryParse(perPage, out int count)
            && count is >= 1 and <= 100)
        {
            query.Add($"per_page={count}");
        }

        return $"?{string.Join('&', query)}";
    }

    private static ErrorOr<GitLabOperationRequest> GetIssue(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields, GitLabFieldNames.IssueIid) is { } iid
            ? new GitLabOperationRequest("GET", $"{prefix}/issues/{iid}")
            : GitLabErrors.InvalidOperation("GetIssue 缺少合法的 issueIid。");

    private static ErrorOr<GitLabOperationRequest> CreateIssue(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        string title = Required(fields, GitLabFieldNames.Title) ?? string.Empty;
        string body = JsonSerializer.Serialize(
            new GitLabIssueBody(title, NullIfEmpty(Field(fields, GitLabFieldNames.Description))),
            GitLabRequestJson.Default.GitLabIssueBody);

        return new GitLabOperationRequest("POST", $"{prefix}/issues", body);
    }

    private static ErrorOr<GitLabOperationRequest> CreateIssueNote(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        if (PositiveNumber(fields, GitLabFieldNames.IssueIid) is not { } iid)
        {
            return GitLabErrors.InvalidOperation("CreateIssueNote 缺少合法的 issueIid。");
        }

        string body = JsonSerializer.Serialize(
            new GitLabNoteBody(Required(fields, GitLabFieldNames.Body) ?? string.Empty),
            GitLabRequestJson.Default.GitLabNoteBody);

        return new GitLabOperationRequest("POST", $"{prefix}/issues/{iid}/notes", body);
    }

    private static ErrorOr<GitLabOperationRequest> GetMergeRequest(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields, GitLabFieldNames.MergeRequestIid) is { } iid
            ? new GitLabOperationRequest("GET", $"{prefix}/merge_requests/{iid}")
            : GitLabErrors.InvalidOperation("GetMergeRequest 缺少合法的 mergeRequestIid。");

    private static ErrorOr<GitLabOperationRequest> CreateMergeRequest(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        GitLabMergeRequestBody payload = new(
            Required(fields, GitLabFieldNames.SourceBranch) ?? string.Empty,
            Required(fields, GitLabFieldNames.TargetBranch) ?? string.Empty,
            Required(fields, GitLabFieldNames.Title) ?? string.Empty,
            NullIfEmpty(Field(fields, GitLabFieldNames.Description)));
        string body = JsonSerializer.Serialize(payload, GitLabRequestJson.Default.GitLabMergeRequestBody);

        return new GitLabOperationRequest("POST", $"{prefix}/merge_requests", body);
    }

    private static string? Required(IReadOnlyDictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static string? Field(IReadOnlyDictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out string? value) ? value : null;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static int? PositiveNumber(IReadOnlyDictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out string? text)
        && int.TryParse(text, out int number)
        && number > 0
            ? number
            : null;
}

/// <summary>创建 Issue 的请求体。</summary>
internal sealed record GitLabIssueBody(
    string Title,
    [property: JsonPropertyName("description")] string? Description);

/// <summary>创建评论的请求体。</summary>
internal sealed record GitLabNoteBody(string Body);

/// <summary>创建合并请求的请求体。</summary>
internal sealed record GitLabMergeRequestBody(
    [property: JsonPropertyName("source_branch")] string SourceBranch,
    [property: JsonPropertyName("target_branch")] string TargetBranch,
    string Title,
    [property: JsonPropertyName("description")] string? Description);

/// <summary>GitLab 请求体的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GitLabIssueBody))]
[JsonSerializable(typeof(GitLabNoteBody))]
[JsonSerializable(typeof(GitLabMergeRequestBody))]
internal sealed partial class GitLabRequestJson : JsonSerializerContext;
