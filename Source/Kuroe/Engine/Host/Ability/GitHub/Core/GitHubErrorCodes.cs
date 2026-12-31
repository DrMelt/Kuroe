using ErrorOr;

namespace Kuroe.Host.Ability.GitHub;

/// <summary>GitHub App 配置、令牌与 API 访问的错误码。</summary>
public static class GitHubErrorCodes
{
    /// <summary>GitHub 配置不合法。</summary>
    public const string Config = "GitHub.Config";

    /// <summary>GitHub App 身份认证失败：私钥不可读、JWT 签发失败或安装令牌不可用。</summary>
    public const string Auth = "GitHub.Auth";

    /// <summary>GitHub API 请求失败。</summary>
    public const string Api = "GitHub.Api";

    /// <summary>GitHub 操作字段不合法。</summary>
    public const string Operation = "GitHub.Operation";
}

/// <summary>GitHub App 集成层的错误构造。</summary>
public static class GitHubErrors
{
    /// <summary>配置内容不合法。</summary>
    public static Error Config(string message) => Error.Validation(GitHubErrorCodes.Config, message);

    /// <summary>身份认证失败。</summary>
    public static Error Auth(string message) => Error.Failure(GitHubErrorCodes.Auth, message);

    /// <summary>API 请求失败。</summary>
    public static Error Api(string message) => Error.Failure(GitHubErrorCodes.Api, message);

    /// <summary>API 请求失败，附带状态码元数据。</summary>
    public static Error Api(int statusCode, string message) =>
        Error.Failure(
            GitHubErrorCodes.Api,
            message,
            new Dictionary<string, object> { [StatusCodeKey] = statusCode });

    /// <summary>操作字段不合法。</summary>
    public static Error InvalidOperation(string message) => Error.Validation(GitHubErrorCodes.Operation, message);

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
