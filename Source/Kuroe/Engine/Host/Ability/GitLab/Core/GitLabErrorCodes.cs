using ErrorOr;

namespace Kuroe.Host.Ability.GitLab;

/// <summary>GitLab 配置、令牌与 API 访问的错误码。</summary>
public static class GitLabErrorCodes
{
    /// <summary>GitLab 配置不合法。</summary>
    public const string Config = "GitLab.Config";

    /// <summary>GitLab 身份认证失败：令牌不可用或认证请求失败。</summary>
    public const string Auth = "GitLab.Auth";

    /// <summary>GitLab API 请求失败。</summary>
    public const string Api = "GitLab.Api";

    /// <summary>GitLab 操作字段不合法。</summary>
    public const string Operation = "GitLab.Operation";
}

/// <summary>GitLab 集成层的错误构造。</summary>
public static class GitLabErrors
{
    /// <summary>配置内容不合法。</summary>
    public static Error Config(string message) => Error.Validation(GitLabErrorCodes.Config, message);

    /// <summary>身份认证失败。</summary>
    public static Error Auth(string message) => Error.Failure(GitLabErrorCodes.Auth, message);

    /// <summary>API 请求失败。</summary>
    public static Error Api(string message) => Error.Failure(GitLabErrorCodes.Api, message);

    /// <summary>API 请求失败，附带状态码元数据。</summary>
    public static Error Api(int statusCode, string message) =>
        Error.Failure(
            GitLabErrorCodes.Api,
            message,
            new Dictionary<string, object> { [StatusCodeKey] = statusCode });

    /// <summary>操作字段不合法。</summary>
    public static Error InvalidOperation(string message) => Error.Validation(GitLabErrorCodes.Operation, message);

    /// <summary>错误元数据里的 API 状态码键。</summary>
    public const string StatusCodeKey = "statusCode";

    /// <summary>从 API 错误的元数据读回状态码，没有时为空。</summary>
    public static int? StatusCode(Error error) =>
        error.Metadata is { } metadata
        && metadata.TryGetValue(StatusCodeKey, out object? value)
        && value is int statusCode
            ? statusCode
            : null;
}
