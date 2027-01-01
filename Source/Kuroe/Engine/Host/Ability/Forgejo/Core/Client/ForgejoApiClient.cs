using ErrorOr;

namespace Kuroe.Host.Ability.Forgejo.Client;

/// <summary>以 Forgejo 访问令牌访问 REST API 的客户端：先取令牌，再带 Authorization: token 发送请求。</summary>
public interface IForgejoApiClient
{
    /// <summary>发送一次需要访问令牌的请求。</summary>
    Task<ErrorOr<ForgejoApiResponse>> SendAsync(
        string method,
        string path,
        string? body = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Forgejo 访问令牌提供方。</summary>
public interface IForgejoAccessTokenProvider
{
    /// <summary>取访问令牌，令牌缺失时给出认证错误。</summary>
    Task<ErrorOr<string>> GetTokenAsync(CancellationToken cancellationToken = default);
}

/// <summary>按启动时读出的令牌提供 Forgejo 访问令牌。</summary>
/// <param name="token">访问令牌文本提供方。</param>
/// <param name="environmentName">令牌来自的环境变量名，用于错误说明。</param>
public sealed class ForgejoAccessTokenProvider(
    Func<string?> token,
    string environmentName) : IForgejoAccessTokenProvider
{
    /// <inheritdoc/>
    public Task<ErrorOr<string>> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        string? value = token();
        return Task.FromResult(
            string.IsNullOrWhiteSpace(value)
                ? (ErrorOr<string>)[ForgejoErrors.Auth($"缺少 Forgejo 访问令牌，请设置环境变量 {environmentName}。")]
                : value);
    }
}

/// <summary>Forgejo API 客户端：把访问令牌与 API 传输组合为可用的请求入口。</summary>
/// <param name="tokens">访问令牌提供方。</param>
/// <param name="transport">API 传输。</param>
public sealed class ForgejoApiClient(
    IForgejoAccessTokenProvider tokens,
    IForgejoApiTransport transport) : IForgejoApiClient
{
    /// <inheritdoc/>
    public async Task<ErrorOr<ForgejoApiResponse>> SendAsync(
        string method,
        string path,
        string? body = null,
        CancellationToken cancellationToken = default)
    {
        ErrorOr<string> token = await tokens.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        if (token.IsError)
        {
            return token.ErrorsOrEmptyList;
        }

        ErrorOr<ForgejoApiResponse> response = await transport.SendAsync(
            new ForgejoApiRequest(method, path, token.Value, body),
            cancellationToken).ConfigureAwait(false);
        if (response.IsError)
        {
            return response.ErrorsOrEmptyList;
        }

        if (response.Value.StatusCode is < 200 or > 299)
        {
            string detail = response.Value.ErrorMessage();
            string message = detail.Length > 0
                ? $"请求 {method} {path} 失败，状态码 {response.Value.StatusCode}：{detail}"
                : $"请求 {method} {path} 失败，状态码 {response.Value.StatusCode}。";
            return [ForgejoErrors.Api(response.Value.StatusCode, message)];
        }

        return response;
    }
}
