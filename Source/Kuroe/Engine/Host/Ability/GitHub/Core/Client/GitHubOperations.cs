using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.GitHub.Client;

/// <summary>GitHub 支持的操作。</summary>
public enum GitHubOperation
{
    /// <summary>读取仓库信息。</summary>
    GetRepository,

    /// <summary>列出 Issue。</summary>
    ListIssues,

    /// <summary>读取拉取请求。</summary>
    GetPullRequest,

    /// <summary>创建 Issue。</summary>
    CreateIssue,

    /// <summary>创建 Issue 评论。</summary>
    CreateIssueComment,

    /// <summary>创建 Check Run。</summary>
    CreateCheckRun,
}

/// <summary>操作字段名常量。</summary>
public static class GitHubFieldNames
{
    /// <summary>Issue 状态过滤。</summary>
    public const string State = "state";

    /// <summary>标签过滤。</summary>
    public const string Labels = "labels";

    /// <summary>每页数量。</summary>
    public const string PerPage = "perPage";

    /// <summary>Issue 或拉取请求编号。</summary>
    public const string Number = "number";

    /// <summary>Issue 标题。</summary>
    public const string Title = "title";

    /// <summary>正文。</summary>
    public const string Body = "body";

    /// <summary>Check Run 名称。</summary>
    public const string Name = "name";

    /// <summary>关联提交 SHA。</summary>
    public const string HeadSha = "headSha";

    /// <summary>Check Run 状态。</summary>
    public const string Status = "status";

    /// <summary>Check Run 结论。</summary>
    public const string Conclusion = "conclusion";

    /// <summary>详情页地址。</summary>
    public const string DetailsUrl = "detailsUrl";

    /// <summary>检查输出标题。</summary>
    public const string OutputTitle = "outputTitle";

    /// <summary>检查输出摘要。</summary>
    public const string OutputSummary = "outputSummary";
}

/// <summary>一次 GitHub 操作的请求构造结果。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record GitHubOperationRequest(string Method, string Path, string? Body = null);

/// <summary>按操作名与字段值构造 GitHub API 请求，供工具与节点共用。</summary>
public static class GitHubOperationRequests
{
    private static readonly string[] IssueStates = ["open", "closed", "all"];
    private static readonly string[] CheckStatuses = ["queued", "in_progress", "completed"];
    private static readonly string[] CheckConclusions =
        ["success", "failure", "neutral", "cancelled", "skipped", "stale", "timed_out", "action_required"];

    /// <summary>按文本名解析操作，名字不区分大小写。</summary>
    public static bool TryParse(string? text, out GitHubOperation operation)
    {
        operation = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (GitHubOperation candidate in Enum.GetValues<GitHubOperation>())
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
    public static string Name(GitHubOperation operation) => operation.ToString();

    /// <summary>操作允许的字段名。</summary>
    public static IReadOnlyList<string> FieldNames(GitHubOperation operation) => operation switch
    {
        GitHubOperation.GetRepository => [],
        GitHubOperation.ListIssues => [GitHubFieldNames.State, GitHubFieldNames.Labels, GitHubFieldNames.PerPage],
        GitHubOperation.GetPullRequest => [GitHubFieldNames.Number],
        GitHubOperation.CreateIssue => [GitHubFieldNames.Title, GitHubFieldNames.Body],
        GitHubOperation.CreateIssueComment => [GitHubFieldNames.Number, GitHubFieldNames.Body],
        GitHubOperation.CreateCheckRun =>
        [
            GitHubFieldNames.Name,
            GitHubFieldNames.HeadSha,
            GitHubFieldNames.Status,
            GitHubFieldNames.Conclusion,
            GitHubFieldNames.DetailsUrl,
            GitHubFieldNames.OutputTitle,
            GitHubFieldNames.OutputSummary,
        ],
        _ => throw new InvalidOperationException($"未知的 GitHub 操作 {operation}。"),
    };

    /// <summary>按操作与字段构造请求。字段值来自端口或工具实参，不合法时返回错误。</summary>
    public static ErrorOr<GitHubOperationRequest> Build(
        GitHubOperation operation,
        GitHubRepository repository,
        IReadOnlyDictionary<string, string> fields)
    {
        if (ValidateFields(operation, fields) is { } invalid)
        {
            return invalid;
        }

        string owner = Uri.EscapeDataString(repository.Owner);
        string name = Uri.EscapeDataString(repository.Name);
        string repoPath = $"/repos/{owner}/{name}";
        try
        {
            return operation switch
            {
                GitHubOperation.GetRepository => new GitHubOperationRequest("GET", repoPath),
                GitHubOperation.ListIssues => ListIssues(repoPath, fields),
                GitHubOperation.GetPullRequest => GetPullRequest(repoPath, fields),
                GitHubOperation.CreateIssue => CreateIssue(repoPath, fields),
                GitHubOperation.CreateIssueComment => CreateIssueComment(repoPath, fields),
                GitHubOperation.CreateCheckRun => CreateCheckRun(repoPath, fields),
                _ => throw new InvalidOperationException($"未知的 GitHub 操作 {operation}。"),
            };
        }
        catch (JsonException ex)
        {
            return GitHubErrors.InvalidOperation($"请求正文序列化失败：{ex.Message}");
        }
    }

    /// <summary>校验操作字段：字段名属于该操作，必填字段齐全，取值合法。
    /// allowPlaceholders 为真时跳过含 {变量} 占位符字段的取值校验，供流程装载期使用。</summary>
    public static Error? ValidateFields(
        GitHubOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders = false)
    {
        IReadOnlyList<string> allowed = FieldNames(operation);
        foreach (string field in fields.Keys)
        {
            if (!allowed.Contains(field, StringComparer.Ordinal))
            {
                return GitHubErrors.InvalidOperation($"GitHub 操作 {Name(operation)} 不支持字段 {field}。");
            }
        }

        if (MissingField(operation, fields, allowPlaceholders) is { } missing)
        {
            return missing;
        }

        if (fields.TryGetValue(GitHubFieldNames.State, out string? state)
            && !HasPlaceholder(fields, GitHubFieldNames.State, allowPlaceholders)
            && !IssueStates.Contains(state, StringComparer.OrdinalIgnoreCase))
        {
            return GitHubErrors.InvalidOperation($"状态 {state} 只能是 {string.Join("、", IssueStates)}。");
        }

        if (fields.TryGetValue(GitHubFieldNames.PerPage, out string? perPage)
            && !HasPlaceholder(fields, GitHubFieldNames.PerPage, allowPlaceholders)
            && (!int.TryParse(perPage, out int count) || count is < 1 or > 100))
        {
            return GitHubErrors.InvalidOperation("perPage 必须是 1 到 100 之间的整数。");
        }

        if (fields.ContainsKey(GitHubFieldNames.Number)
            && !HasPlaceholder(fields, GitHubFieldNames.Number, allowPlaceholders)
            && PositiveNumber(fields) is null)
        {
            return GitHubErrors.InvalidOperation("number 必须是正整数。");
        }

        if (fields.TryGetValue(GitHubFieldNames.Status, out string? status)
            && !HasPlaceholder(fields, GitHubFieldNames.Status, allowPlaceholders)
            && !CheckStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
        {
            return GitHubErrors.InvalidOperation($"CreateCheckRun 的 status 不合法：{status}。");
        }

        if (fields.TryGetValue(GitHubFieldNames.Conclusion, out string? conclusion)
            && !HasPlaceholder(fields, GitHubFieldNames.Conclusion, allowPlaceholders)
            && InvalidConclusion(conclusion) is { } invalidConclusion)
        {
            return invalidConclusion;
        }

        if (!HasPlaceholder(fields, GitHubFieldNames.Status, allowPlaceholders)
            && !HasPlaceholder(fields, GitHubFieldNames.Conclusion, allowPlaceholders)
            && CheckRunStateError(fields) is { } invalidState)
        {
            return invalidState;
        }

        return null;
    }

    private static Error? CheckRunStateError(IReadOnlyDictionary<string, string> fields)
    {
        string status = Field(fields, GitHubFieldNames.Status) ?? "queued";
        string? conclusion = NullIfEmpty(Field(fields, GitHubFieldNames.Conclusion));
        if (conclusion is not null && !status.Equals("completed", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubErrors.InvalidOperation("CreateCheckRun 的 conclusion 只能在 status 为 completed 时给出。");
        }

        if (conclusion is null && status.Equals("completed", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubErrors.InvalidOperation("CreateCheckRun 的 status 为 completed 时必须给出 conclusion。");
        }

        return null;
    }

    private static Error? MissingField(
        GitHubOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders)
    {
        bool Missing(string name) => Required(fields, name) is null && !HasPlaceholder(fields, name, allowPlaceholders);
        return operation switch
        {
            GitHubOperation.GetPullRequest when Missing(GitHubFieldNames.Number) =>
                GitHubErrors.InvalidOperation("GetPullRequest 缺少合法的 number。"),
            GitHubOperation.CreateIssue when Missing(GitHubFieldNames.Title) =>
                GitHubErrors.InvalidOperation("CreateIssue 缺少 title。"),
            GitHubOperation.CreateIssueComment when Missing(GitHubFieldNames.Number) =>
                GitHubErrors.InvalidOperation("CreateIssueComment 缺少合法的 number。"),
            GitHubOperation.CreateIssueComment when Missing(GitHubFieldNames.Body) =>
                GitHubErrors.InvalidOperation("CreateIssueComment 缺少 body。"),
            GitHubOperation.CreateCheckRun when Missing(GitHubFieldNames.Name) =>
                GitHubErrors.InvalidOperation("CreateCheckRun 缺少 name。"),
            GitHubOperation.CreateCheckRun when Missing(GitHubFieldNames.HeadSha) =>
                GitHubErrors.InvalidOperation("CreateCheckRun 缺少 headSha。"),
            _ => null,
        };
    }

    private static Error? InvalidConclusion(string value) =>
        string.IsNullOrWhiteSpace(value) || CheckConclusions.Contains(value, StringComparer.OrdinalIgnoreCase)
            ? null
            : GitHubErrors.InvalidOperation($"CreateCheckRun 的 conclusion 不合法：{value}。");

    private static bool HasPlaceholder(
        IReadOnlyDictionary<string, string> fields,
        string name,
        bool allowPlaceholders) =>
        allowPlaceholders
        && fields.TryGetValue(name, out string? value)
        && PathTemplate.Placeholders(value).Count > 0;

    private static ErrorOr<GitHubOperationRequest> ListIssues(
        string repoPath,
        IReadOnlyDictionary<string, string> fields) =>
        new GitHubOperationRequest("GET", $"{repoPath}/issues{BuildIssueQuery(fields)}");

    private static string BuildIssueQuery(IReadOnlyDictionary<string, string> fields)
    {
        List<string> query = [];
        string state = Field(fields, GitHubFieldNames.State) ?? "open";
        if (!IssueStates.Contains(state, StringComparer.OrdinalIgnoreCase))
        {
            return $"?state={Uri.EscapeDataString(state)}";
        }

        query.Add($"state={state.ToLowerInvariant()}");
        if (Field(fields, GitHubFieldNames.Labels) is { Length: > 0 } labels)
        {
            query.Add($"labels={Uri.EscapeDataString(labels)}");
        }

        if (Field(fields, GitHubFieldNames.PerPage) is { Length: > 0 } perPage
            && int.TryParse(perPage, out int count)
            && count is >= 1 and <= 100)
        {
            query.Add($"per_page={count}");
        }

        return $"?{string.Join('&', query)}";
    }

    private static ErrorOr<GitHubOperationRequest> GetPullRequest(
        string repoPath,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields) is { } number
            ? new GitHubOperationRequest("GET", $"{repoPath}/pulls/{number}")
            : GitHubErrors.InvalidOperation("GetPullRequest 缺少合法的 number。");

    private static ErrorOr<GitHubOperationRequest> CreateIssue(
        string repoPath,
        IReadOnlyDictionary<string, string> fields)
    {
        string title = Required(fields, GitHubFieldNames.Title) ?? string.Empty;
        string body = JsonSerializer.Serialize(
            new GitHubIssueBody(title, NullIfEmpty(Field(fields, GitHubFieldNames.Body))),
            GitHubRequestJson.Default.GitHubIssueBody);

        return new GitHubOperationRequest("POST", $"{repoPath}/issues", body);
    }

    private static ErrorOr<GitHubOperationRequest> CreateIssueComment(
        string repoPath,
        IReadOnlyDictionary<string, string> fields)
    {
        if (PositiveNumber(fields) is not { } number)
        {
            return GitHubErrors.InvalidOperation("CreateIssueComment 缺少合法的 number。");
        }

        string body = JsonSerializer.Serialize(
            new GitHubCommentBody(Required(fields, GitHubFieldNames.Body) ?? string.Empty),
            GitHubRequestJson.Default.GitHubCommentBody);

        return new GitHubOperationRequest("POST", $"{repoPath}/issues/{number}/comments", body);
    }

    private static ErrorOr<GitHubOperationRequest> CreateCheckRun(
        string repoPath,
        IReadOnlyDictionary<string, string> fields)
    {
        string name = Required(fields, GitHubFieldNames.Name) ?? string.Empty;
        string headSha = Required(fields, GitHubFieldNames.HeadSha) ?? string.Empty;
        string status = Field(fields, GitHubFieldNames.Status) ?? "queued";
        string? conclusion = NullIfEmpty(Field(fields, GitHubFieldNames.Conclusion));
        string? outputTitle = NullIfEmpty(Field(fields, GitHubFieldNames.OutputTitle));
        string? outputSummary = NullIfEmpty(Field(fields, GitHubFieldNames.OutputSummary));
        GitHubCheckRunOutput? output = outputTitle is null && outputSummary is null
            ? null
            : new GitHubCheckRunOutput(outputTitle ?? name, outputSummary ?? string.Empty);

        GitHubCheckRunBody payload = new(
            name,
            headSha,
            status.ToLowerInvariant(),
            conclusion?.ToLowerInvariant(),
            NullIfEmpty(Field(fields, GitHubFieldNames.DetailsUrl)),
            output);
        string body = JsonSerializer.Serialize(payload, GitHubRequestJson.Default.GitHubCheckRunBody);

        return new GitHubOperationRequest("POST", $"{repoPath}/check-runs", body);
    }

    private static string? Required(IReadOnlyDictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static string? Field(IReadOnlyDictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out string? value) ? value : null;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static int? PositiveNumber(IReadOnlyDictionary<string, string> fields) =>
        fields.TryGetValue(GitHubFieldNames.Number, out string? text)
        && int.TryParse(text, out int number)
        && number > 0
            ? number
            : null;
}

/// <summary>创建 Issue 的请求体。</summary>
internal sealed record GitHubIssueBody(string Title, string? Body);

/// <summary>创建评论的请求体。</summary>
internal sealed record GitHubCommentBody(string Body);

/// <summary>创建 Check Run 的请求体。</summary>
internal sealed record GitHubCheckRunBody(
    string Name,
    [property: JsonPropertyName("head_sha")] string HeadSha,
    string Status,
    string? Conclusion,
    [property: JsonPropertyName("details_url")] string? DetailsUrl,
    GitHubCheckRunOutput? Output);

/// <summary>Check Run 的输出</summary>
internal sealed record GitHubCheckRunOutput(string Title, string Summary);

/// <summary>GitHub 请求体的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GitHubIssueBody))]
[JsonSerializable(typeof(GitHubCommentBody))]
[JsonSerializable(typeof(GitHubCheckRunBody))]
[JsonSerializable(typeof(GitHubCheckRunOutput))]
internal sealed partial class GitHubRequestJson : JsonSerializerContext;
