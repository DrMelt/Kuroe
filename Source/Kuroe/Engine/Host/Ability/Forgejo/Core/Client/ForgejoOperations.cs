using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Forgejo.Client;

/// <summary>Forgejo 支持的操作。</summary>
public enum ForgejoOperation
{
    /// <summary>读取仓库信息。</summary>
    GetRepository,

    /// <summary>列出 Issue。</summary>
    ListIssues,

    /// <summary>读取单个 Issue。</summary>
    GetIssue,

    /// <summary>读取拉取请求。</summary>
    GetPullRequest,

    /// <summary>创建 Issue。</summary>
    CreateIssue,

    /// <summary>在 Issue 或拉取请求上创建评论。</summary>
    CreateIssueComment,

    /// <summary>创建拉取请求。</summary>
    CreatePullRequest,

    /// <summary>在提交上创建状态。</summary>
    CreateCommitStatus,
}

/// <summary>操作字段名常量。</summary>
public static class ForgejoFieldNames
{
    /// <summary>Issue 状态过滤。</summary>
    public const string State = "state";

    /// <summary>标签过滤。</summary>
    public const string Labels = "labels";

    /// <summary>每页数量。</summary>
    public const string Limit = "limit";

    /// <summary>Issue 或拉取请求编号。</summary>
    public const string Number = "number";

    /// <summary>Issue 标题。</summary>
    public const string Title = "title";

    /// <summary>Issue 或拉取请求正文。</summary>
    public const string Body = "body";

    /// <summary>拉取请求源分支。</summary>
    public const string Head = "head";

    /// <summary>拉取请求目标分支。</summary>
    public const string Base = "base";

    /// <summary>提交 SHA。</summary>
    public const string Sha = "sha";

    /// <summary>提交状态。</summary>
    public const string Status = "status";

    /// <summary>状态上下文名。</summary>
    public const string Context = "context";

    /// <summary>状态说明。</summary>
    public const string Description = "description";

    /// <summary>状态详情页地址。</summary>
    public const string TargetUrl = "targetUrl";
}

/// <summary>一次 Forgejo 操作的请求构造结果。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record ForgejoOperationRequest(string Method, string Path, string? Body = null);

/// <summary>按操作名与字段值构造 Forgejo API 请求，供工具与节点共用。</summary>
public static class ForgejoOperationRequests
{
    private static readonly string[] IssueStates = ["open", "closed", "all"];
    private static readonly string[] CommitStatusStates =
        ["pending", "success", "error", "failure", "warning", "skipped"];

    /// <summary>按文本名解析操作，名字不区分大小写。</summary>
    public static bool TryParse(string? text, out ForgejoOperation operation)
    {
        operation = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (ForgejoOperation candidate in Enum.GetValues<ForgejoOperation>())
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
    public static string Name(ForgejoOperation operation) => operation.ToString();

    /// <summary>操作允许的字段名。</summary>
    public static IReadOnlyList<string> FieldNames(ForgejoOperation operation) => operation switch
    {
        ForgejoOperation.GetRepository => [],
        ForgejoOperation.ListIssues => [ForgejoFieldNames.State, ForgejoFieldNames.Labels, ForgejoFieldNames.Limit],
        ForgejoOperation.GetIssue => [ForgejoFieldNames.Number],
        ForgejoOperation.GetPullRequest => [ForgejoFieldNames.Number],
        ForgejoOperation.CreateIssue => [ForgejoFieldNames.Title, ForgejoFieldNames.Body],
        ForgejoOperation.CreateIssueComment => [ForgejoFieldNames.Number, ForgejoFieldNames.Body],
        ForgejoOperation.CreatePullRequest =>
        [
            ForgejoFieldNames.Head,
            ForgejoFieldNames.Base,
            ForgejoFieldNames.Title,
            ForgejoFieldNames.Body,
        ],
        ForgejoOperation.CreateCommitStatus =>
        [
            ForgejoFieldNames.Sha,
            ForgejoFieldNames.Status,
            ForgejoFieldNames.Context,
            ForgejoFieldNames.Description,
            ForgejoFieldNames.TargetUrl,
        ],
        _ => throw new InvalidOperationException($"未知的 Forgejo 操作 {operation}。"),
    };

    /// <summary>按操作与字段构造请求。字段值来自端口或工具实参，不合法时返回错误。</summary>
    public static ErrorOr<ForgejoOperationRequest> Build(
        ForgejoOperation operation,
        ForgejoRepository repository,
        IReadOnlyDictionary<string, string> fields)
    {
        if (ValidateFields(operation, fields) is { } invalid)
        {
            return invalid;
        }

        string owner = Uri.EscapeDataString(repository.Owner);
        string name = Uri.EscapeDataString(repository.Name);
        string prefix = $"/repos/{owner}/{name}";
        try
        {
            return operation switch
            {
                ForgejoOperation.GetRepository => new ForgejoOperationRequest("GET", prefix),
                ForgejoOperation.ListIssues => ListIssues(prefix, fields),
                ForgejoOperation.GetIssue => GetIssue(prefix, fields),
                ForgejoOperation.GetPullRequest => GetPullRequest(prefix, fields),
                ForgejoOperation.CreateIssue => CreateIssue(prefix, fields),
                ForgejoOperation.CreateIssueComment => CreateIssueComment(prefix, fields),
                ForgejoOperation.CreatePullRequest => CreatePullRequest(prefix, fields),
                ForgejoOperation.CreateCommitStatus => CreateCommitStatus(prefix, fields),
                _ => throw new InvalidOperationException($"未知的 Forgejo 操作 {operation}。"),
            };
        }
        catch (JsonException ex)
        {
            return ForgejoErrors.InvalidOperation($"请求正文序列化失败：{ex.Message}");
        }
    }

    /// <summary>校验操作字段：字段名属于该操作，必填字段齐全，取值合法。
    /// allowPlaceholders 为真时跳过含 {变量} 占位符字段的取值校验，供流程装载期使用。</summary>
    public static Error? ValidateFields(
        ForgejoOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders = false)
    {
        IReadOnlyList<string> allowed = FieldNames(operation);
        foreach (string field in fields.Keys)
        {
            if (!allowed.Contains(field, StringComparer.Ordinal))
            {
                return ForgejoErrors.InvalidOperation($"Forgejo 操作 {Name(operation)} 不支持字段 {field}。");
            }
        }

        if (MissingField(operation, fields, allowPlaceholders) is { } missing)
        {
            return missing;
        }

        if (fields.TryGetValue(ForgejoFieldNames.State, out string? state)
            && !HasPlaceholder(fields, ForgejoFieldNames.State, allowPlaceholders)
            && !IssueStates.Contains(state, StringComparer.OrdinalIgnoreCase))
        {
            return ForgejoErrors.InvalidOperation($"状态 {state} 只能是 {string.Join("、", IssueStates)}。");
        }

        if (fields.TryGetValue(ForgejoFieldNames.Limit, out string? limit)
            && !HasPlaceholder(fields, ForgejoFieldNames.Limit, allowPlaceholders)
            && (!int.TryParse(limit, out int count) || count is < 1 or > 50))
        {
            return ForgejoErrors.InvalidOperation("limit 必须是 1 到 50 之间的整数。");
        }

        if (fields.ContainsKey(ForgejoFieldNames.Number)
            && !HasPlaceholder(fields, ForgejoFieldNames.Number, allowPlaceholders)
            && PositiveNumber(fields, ForgejoFieldNames.Number) is null)
        {
            return ForgejoErrors.InvalidOperation("number 必须是正整数。");
        }

        if (fields.ContainsKey(ForgejoFieldNames.Sha)
            && !HasPlaceholder(fields, ForgejoFieldNames.Sha, allowPlaceholders)
            && !IsSha(Field(fields, ForgejoFieldNames.Sha)))
        {
            return ForgejoErrors.InvalidOperation("sha 必须是合法的十六进制提交标识。");
        }

        if (fields.TryGetValue(ForgejoFieldNames.Status, out string? status)
            && !HasPlaceholder(fields, ForgejoFieldNames.Status, allowPlaceholders)
            && !CommitStatusStates.Contains(status, StringComparer.OrdinalIgnoreCase))
        {
            return ForgejoErrors.InvalidOperation($"CreateCommitStatus 的 status 不合法：{status}。");
        }

        return null;
    }

    private static Error? MissingField(
        ForgejoOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders)
    {
        bool Missing(string name) => Required(fields, name) is null && !HasPlaceholder(fields, name, allowPlaceholders);
        return operation switch
        {
            ForgejoOperation.GetIssue when Missing(ForgejoFieldNames.Number) =>
                ForgejoErrors.InvalidOperation("GetIssue 缺少合法的 number。"),
            ForgejoOperation.GetPullRequest when Missing(ForgejoFieldNames.Number) =>
                ForgejoErrors.InvalidOperation("GetPullRequest 缺少合法的 number。"),
            ForgejoOperation.CreateIssue when Missing(ForgejoFieldNames.Title) =>
                ForgejoErrors.InvalidOperation("CreateIssue 缺少 title。"),
            ForgejoOperation.CreateIssueComment when Missing(ForgejoFieldNames.Number) =>
                ForgejoErrors.InvalidOperation("CreateIssueComment 缺少合法的 number。"),
            ForgejoOperation.CreateIssueComment when Missing(ForgejoFieldNames.Body) =>
                ForgejoErrors.InvalidOperation("CreateIssueComment 缺少 body。"),
            ForgejoOperation.CreatePullRequest when Missing(ForgejoFieldNames.Head) =>
                ForgejoErrors.InvalidOperation("CreatePullRequest 缺少 head。"),
            ForgejoOperation.CreatePullRequest when Missing(ForgejoFieldNames.Base) =>
                ForgejoErrors.InvalidOperation("CreatePullRequest 缺少 base。"),
            ForgejoOperation.CreatePullRequest when Missing(ForgejoFieldNames.Title) =>
                ForgejoErrors.InvalidOperation("CreatePullRequest 缺少 title。"),
            ForgejoOperation.CreateCommitStatus when Missing(ForgejoFieldNames.Sha) =>
                ForgejoErrors.InvalidOperation("CreateCommitStatus 缺少 sha。"),
            ForgejoOperation.CreateCommitStatus when Missing(ForgejoFieldNames.Status) =>
                ForgejoErrors.InvalidOperation("CreateCommitStatus 缺少 status。"),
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

    private static ErrorOr<ForgejoOperationRequest> ListIssues(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        new ForgejoOperationRequest("GET", $"{prefix}/issues{BuildIssueQuery(fields)}");

    private static string BuildIssueQuery(IReadOnlyDictionary<string, string> fields)
    {
        List<string> query = [];
        string state = Field(fields, ForgejoFieldNames.State) ?? "open";
        query.Add($"state={state.ToLowerInvariant()}");
        if (Field(fields, ForgejoFieldNames.Labels) is { Length: > 0 } labels)
        {
            query.Add($"labels={Uri.EscapeDataString(labels)}");
        }

        if (Field(fields, ForgejoFieldNames.Limit) is { Length: > 0 } limit
            && int.TryParse(limit, out int count)
            && count is >= 1 and <= 50)
        {
            query.Add($"limit={count}");
        }

        return $"?{string.Join('&', query)}";
    }

    private static ErrorOr<ForgejoOperationRequest> GetIssue(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields, ForgejoFieldNames.Number) is { } number
            ? new ForgejoOperationRequest("GET", $"{prefix}/issues/{number}")
            : ForgejoErrors.InvalidOperation("GetIssue 缺少合法的 number。");

    private static ErrorOr<ForgejoOperationRequest> GetPullRequest(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields, ForgejoFieldNames.Number) is { } number
            ? new ForgejoOperationRequest("GET", $"{prefix}/pulls/{number}")
            : ForgejoErrors.InvalidOperation("GetPullRequest 缺少合法的 number。");

    private static ErrorOr<ForgejoOperationRequest> CreateIssue(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        string title = Required(fields, ForgejoFieldNames.Title) ?? string.Empty;
        string body = JsonSerializer.Serialize(
            new ForgejoIssueBody(title, NullIfEmpty(Field(fields, ForgejoFieldNames.Body))),
            ForgejoRequestJson.Default.ForgejoIssueBody);

        return new ForgejoOperationRequest("POST", $"{prefix}/issues", body);
    }

    private static ErrorOr<ForgejoOperationRequest> CreateIssueComment(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        if (PositiveNumber(fields, ForgejoFieldNames.Number) is not { } number)
        {
            return ForgejoErrors.InvalidOperation("CreateIssueComment 缺少合法的 number。");
        }

        string body = JsonSerializer.Serialize(
            new ForgejoCommentBody(Required(fields, ForgejoFieldNames.Body) ?? string.Empty),
            ForgejoRequestJson.Default.ForgejoCommentBody);

        return new ForgejoOperationRequest("POST", $"{prefix}/issues/{number}/comments", body);
    }

    private static ErrorOr<ForgejoOperationRequest> CreatePullRequest(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        ForgejoPullRequestBody payload = new(
            Required(fields, ForgejoFieldNames.Head) ?? string.Empty,
            Required(fields, ForgejoFieldNames.Base) ?? string.Empty,
            Required(fields, ForgejoFieldNames.Title) ?? string.Empty,
            NullIfEmpty(Field(fields, ForgejoFieldNames.Body)));
        string body = JsonSerializer.Serialize(payload, ForgejoRequestJson.Default.ForgejoPullRequestBody);

        return new ForgejoOperationRequest("POST", $"{prefix}/pulls", body);
    }

    private static ErrorOr<ForgejoOperationRequest> CreateCommitStatus(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        string sha = Required(fields, ForgejoFieldNames.Sha) ?? string.Empty;
        string status = Required(fields, ForgejoFieldNames.Status) ?? string.Empty;
        ForgejoCommitStatusBody payload = new(
            status.ToLowerInvariant(),
            NullIfEmpty(Field(fields, ForgejoFieldNames.Context)),
            NullIfEmpty(Field(fields, ForgejoFieldNames.Description)),
            NullIfEmpty(Field(fields, ForgejoFieldNames.TargetUrl)));
        string body = JsonSerializer.Serialize(payload, ForgejoRequestJson.Default.ForgejoCommitStatusBody);

        return new ForgejoOperationRequest(
            "POST",
            $"{prefix}/statuses/{Uri.EscapeDataString(sha)}",
            body);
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

    private static bool IsSha(string? value) =>
        value is { Length: >= 7 and <= 64 }
        && value.All(char.IsAsciiHexDigit);
}

/// <summary>创建 Issue 的请求体。</summary>
internal sealed record ForgejoIssueBody(string Title, string? Body);

/// <summary>创建评论的请求体。</summary>
internal sealed record ForgejoCommentBody(string Body);

/// <summary>创建拉取请求的请求体。</summary>
internal sealed record ForgejoPullRequestBody(string Head, string Base, string Title, string? Body);

/// <summary>创建提交状态的请求体。</summary>
internal sealed record ForgejoCommitStatusBody(
    string State,
    string? Context,
    string? Description,
    [property: JsonPropertyName("target_url")] string? TargetUrl);

/// <summary>Forgejo 请求体的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ForgejoIssueBody))]
[JsonSerializable(typeof(ForgejoCommentBody))]
[JsonSerializable(typeof(ForgejoPullRequestBody))]
[JsonSerializable(typeof(ForgejoCommitStatusBody))]
internal sealed partial class ForgejoRequestJson : JsonSerializerContext;
