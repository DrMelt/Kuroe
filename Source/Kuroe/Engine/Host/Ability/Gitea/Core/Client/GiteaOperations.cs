using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Gitea.Client;

/// <summary>Gitea 支持的操作。</summary>
public enum GiteaOperation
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
public static class GiteaFieldNames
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

/// <summary>一次 Gitea 操作的请求构造结果。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record GiteaOperationRequest(string Method, string Path, string? Body = null);

/// <summary>按操作名与字段值构造 Gitea API 请求，供工具与节点共用。</summary>
public static class GiteaOperationRequests
{
    private static readonly string[] IssueStates = ["open", "closed", "all"];
    private static readonly string[] CommitStatusStates =
        ["pending", "success", "error", "failure", "warning", "skipped"];

    /// <summary>按文本名解析操作，名字不区分大小写。</summary>
    public static bool TryParse(string? text, out GiteaOperation operation)
    {
        operation = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (GiteaOperation candidate in Enum.GetValues<GiteaOperation>())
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
    public static string Name(GiteaOperation operation) => operation.ToString();

    /// <summary>操作允许的字段名。</summary>
    public static IReadOnlyList<string> FieldNames(GiteaOperation operation) => operation switch
    {
        GiteaOperation.GetRepository => [],
        GiteaOperation.ListIssues => [GiteaFieldNames.State, GiteaFieldNames.Labels, GiteaFieldNames.Limit],
        GiteaOperation.GetIssue => [GiteaFieldNames.Number],
        GiteaOperation.GetPullRequest => [GiteaFieldNames.Number],
        GiteaOperation.CreateIssue => [GiteaFieldNames.Title, GiteaFieldNames.Body],
        GiteaOperation.CreateIssueComment => [GiteaFieldNames.Number, GiteaFieldNames.Body],
        GiteaOperation.CreatePullRequest =>
        [
            GiteaFieldNames.Head,
            GiteaFieldNames.Base,
            GiteaFieldNames.Title,
            GiteaFieldNames.Body,
        ],
        GiteaOperation.CreateCommitStatus =>
        [
            GiteaFieldNames.Sha,
            GiteaFieldNames.Status,
            GiteaFieldNames.Context,
            GiteaFieldNames.Description,
            GiteaFieldNames.TargetUrl,
        ],
        _ => throw new InvalidOperationException($"未知的 Gitea 操作 {operation}。"),
    };

    /// <summary>按操作与字段构造请求。字段值来自端口或工具实参，不合法时返回错误。</summary>
    public static ErrorOr<GiteaOperationRequest> Build(
        GiteaOperation operation,
        GiteaRepository repository,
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
                GiteaOperation.GetRepository => new GiteaOperationRequest("GET", prefix),
                GiteaOperation.ListIssues => ListIssues(prefix, fields),
                GiteaOperation.GetIssue => GetIssue(prefix, fields),
                GiteaOperation.GetPullRequest => GetPullRequest(prefix, fields),
                GiteaOperation.CreateIssue => CreateIssue(prefix, fields),
                GiteaOperation.CreateIssueComment => CreateIssueComment(prefix, fields),
                GiteaOperation.CreatePullRequest => CreatePullRequest(prefix, fields),
                GiteaOperation.CreateCommitStatus => CreateCommitStatus(prefix, fields),
                _ => throw new InvalidOperationException($"未知的 Gitea 操作 {operation}。"),
            };
        }
        catch (JsonException ex)
        {
            return GiteaErrors.InvalidOperation($"请求正文序列化失败：{ex.Message}");
        }
    }

    /// <summary>校验操作字段：字段名属于该操作，必填字段齐全，取值合法。
    /// allowPlaceholders 为真时跳过含 {变量} 占位符字段的取值校验，供流程装载期使用。</summary>
    public static Error? ValidateFields(
        GiteaOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders = false)
    {
        IReadOnlyList<string> allowed = FieldNames(operation);
        foreach (string field in fields.Keys)
        {
            if (!allowed.Contains(field, StringComparer.Ordinal))
            {
                return GiteaErrors.InvalidOperation($"Gitea 操作 {Name(operation)} 不支持字段 {field}。");
            }
        }

        if (MissingField(operation, fields, allowPlaceholders) is { } missing)
        {
            return missing;
        }

        if (fields.TryGetValue(GiteaFieldNames.State, out string? state)
            && !HasPlaceholder(fields, GiteaFieldNames.State, allowPlaceholders)
            && !IssueStates.Contains(state, StringComparer.OrdinalIgnoreCase))
        {
            return GiteaErrors.InvalidOperation($"状态 {state} 只能是 {string.Join("、", IssueStates)}。");
        }

        if (fields.TryGetValue(GiteaFieldNames.Limit, out string? limit)
            && !HasPlaceholder(fields, GiteaFieldNames.Limit, allowPlaceholders)
            && (!int.TryParse(limit, out int count) || count is < 1 or > 50))
        {
            return GiteaErrors.InvalidOperation("limit 必须是 1 到 50 之间的整数。");
        }

        if (fields.ContainsKey(GiteaFieldNames.Number)
            && !HasPlaceholder(fields, GiteaFieldNames.Number, allowPlaceholders)
            && PositiveNumber(fields, GiteaFieldNames.Number) is null)
        {
            return GiteaErrors.InvalidOperation("number 必须是正整数。");
        }

        if (fields.ContainsKey(GiteaFieldNames.Sha)
            && !HasPlaceholder(fields, GiteaFieldNames.Sha, allowPlaceholders)
            && !IsSha(Field(fields, GiteaFieldNames.Sha)))
        {
            return GiteaErrors.InvalidOperation("sha 必须是合法的十六进制提交标识。");
        }

        if (fields.TryGetValue(GiteaFieldNames.Status, out string? status)
            && !HasPlaceholder(fields, GiteaFieldNames.Status, allowPlaceholders)
            && !CommitStatusStates.Contains(status, StringComparer.OrdinalIgnoreCase))
        {
            return GiteaErrors.InvalidOperation($"CreateCommitStatus 的 status 不合法：{status}。");
        }

        return null;
    }

    private static Error? MissingField(
        GiteaOperation operation,
        IReadOnlyDictionary<string, string> fields,
        bool allowPlaceholders)
    {
        bool Missing(string name) => Required(fields, name) is null && !HasPlaceholder(fields, name, allowPlaceholders);
        return operation switch
        {
            GiteaOperation.GetIssue when Missing(GiteaFieldNames.Number) =>
                GiteaErrors.InvalidOperation("GetIssue 缺少合法的 number。"),
            GiteaOperation.GetPullRequest when Missing(GiteaFieldNames.Number) =>
                GiteaErrors.InvalidOperation("GetPullRequest 缺少合法的 number。"),
            GiteaOperation.CreateIssue when Missing(GiteaFieldNames.Title) =>
                GiteaErrors.InvalidOperation("CreateIssue 缺少 title。"),
            GiteaOperation.CreateIssueComment when Missing(GiteaFieldNames.Number) =>
                GiteaErrors.InvalidOperation("CreateIssueComment 缺少合法的 number。"),
            GiteaOperation.CreateIssueComment when Missing(GiteaFieldNames.Body) =>
                GiteaErrors.InvalidOperation("CreateIssueComment 缺少 body。"),
            GiteaOperation.CreatePullRequest when Missing(GiteaFieldNames.Head) =>
                GiteaErrors.InvalidOperation("CreatePullRequest 缺少 head。"),
            GiteaOperation.CreatePullRequest when Missing(GiteaFieldNames.Base) =>
                GiteaErrors.InvalidOperation("CreatePullRequest 缺少 base。"),
            GiteaOperation.CreatePullRequest when Missing(GiteaFieldNames.Title) =>
                GiteaErrors.InvalidOperation("CreatePullRequest 缺少 title。"),
            GiteaOperation.CreateCommitStatus when Missing(GiteaFieldNames.Sha) =>
                GiteaErrors.InvalidOperation("CreateCommitStatus 缺少 sha。"),
            GiteaOperation.CreateCommitStatus when Missing(GiteaFieldNames.Status) =>
                GiteaErrors.InvalidOperation("CreateCommitStatus 缺少 status。"),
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

    private static ErrorOr<GiteaOperationRequest> ListIssues(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        new GiteaOperationRequest("GET", $"{prefix}/issues{BuildIssueQuery(fields)}");

    private static string BuildIssueQuery(IReadOnlyDictionary<string, string> fields)
    {
        List<string> query = [];
        string state = Field(fields, GiteaFieldNames.State) ?? "open";
        query.Add($"state={state.ToLowerInvariant()}");
        if (Field(fields, GiteaFieldNames.Labels) is { Length: > 0 } labels)
        {
            query.Add($"labels={Uri.EscapeDataString(labels)}");
        }

        if (Field(fields, GiteaFieldNames.Limit) is { Length: > 0 } limit
            && int.TryParse(limit, out int count)
            && count is >= 1 and <= 50)
        {
            query.Add($"limit={count}");
        }

        return $"?{string.Join('&', query)}";
    }

    private static ErrorOr<GiteaOperationRequest> GetIssue(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields, GiteaFieldNames.Number) is { } number
            ? new GiteaOperationRequest("GET", $"{prefix}/issues/{number}")
            : GiteaErrors.InvalidOperation("GetIssue 缺少合法的 number。");

    private static ErrorOr<GiteaOperationRequest> GetPullRequest(
        string prefix,
        IReadOnlyDictionary<string, string> fields) =>
        PositiveNumber(fields, GiteaFieldNames.Number) is { } number
            ? new GiteaOperationRequest("GET", $"{prefix}/pulls/{number}")
            : GiteaErrors.InvalidOperation("GetPullRequest 缺少合法的 number。");

    private static ErrorOr<GiteaOperationRequest> CreateIssue(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        string title = Required(fields, GiteaFieldNames.Title) ?? string.Empty;
        string body = JsonSerializer.Serialize(
            new GiteaIssueBody(title, NullIfEmpty(Field(fields, GiteaFieldNames.Body))),
            GiteaRequestJson.Default.GiteaIssueBody);

        return new GiteaOperationRequest("POST", $"{prefix}/issues", body);
    }

    private static ErrorOr<GiteaOperationRequest> CreateIssueComment(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        if (PositiveNumber(fields, GiteaFieldNames.Number) is not { } number)
        {
            return GiteaErrors.InvalidOperation("CreateIssueComment 缺少合法的 number。");
        }

        string body = JsonSerializer.Serialize(
            new GiteaCommentBody(Required(fields, GiteaFieldNames.Body) ?? string.Empty),
            GiteaRequestJson.Default.GiteaCommentBody);

        return new GiteaOperationRequest("POST", $"{prefix}/issues/{number}/comments", body);
    }

    private static ErrorOr<GiteaOperationRequest> CreatePullRequest(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        GiteaPullRequestBody payload = new(
            Required(fields, GiteaFieldNames.Head) ?? string.Empty,
            Required(fields, GiteaFieldNames.Base) ?? string.Empty,
            Required(fields, GiteaFieldNames.Title) ?? string.Empty,
            NullIfEmpty(Field(fields, GiteaFieldNames.Body)));
        string body = JsonSerializer.Serialize(payload, GiteaRequestJson.Default.GiteaPullRequestBody);

        return new GiteaOperationRequest("POST", $"{prefix}/pulls", body);
    }

    private static ErrorOr<GiteaOperationRequest> CreateCommitStatus(
        string prefix,
        IReadOnlyDictionary<string, string> fields)
    {
        string sha = Required(fields, GiteaFieldNames.Sha) ?? string.Empty;
        string status = Required(fields, GiteaFieldNames.Status) ?? string.Empty;
        GiteaCommitStatusBody payload = new(
            status.ToLowerInvariant(),
            NullIfEmpty(Field(fields, GiteaFieldNames.Context)),
            NullIfEmpty(Field(fields, GiteaFieldNames.Description)),
            NullIfEmpty(Field(fields, GiteaFieldNames.TargetUrl)));
        string body = JsonSerializer.Serialize(payload, GiteaRequestJson.Default.GiteaCommitStatusBody);

        return new GiteaOperationRequest(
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
internal sealed record GiteaIssueBody(string Title, string? Body);

/// <summary>创建评论的请求体。</summary>
internal sealed record GiteaCommentBody(string Body);

/// <summary>创建拉取请求的请求体。</summary>
internal sealed record GiteaPullRequestBody(string Head, string Base, string Title, string? Body);

/// <summary>创建提交状态的请求体。</summary>
internal sealed record GiteaCommitStatusBody(
    string State,
    string? Context,
    string? Description,
    [property: JsonPropertyName("target_url")] string? TargetUrl);

/// <summary>Gitea 请求体的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GiteaIssueBody))]
[JsonSerializable(typeof(GiteaCommentBody))]
[JsonSerializable(typeof(GiteaPullRequestBody))]
[JsonSerializable(typeof(GiteaCommitStatusBody))]
internal sealed partial class GiteaRequestJson : JsonSerializerContext;
