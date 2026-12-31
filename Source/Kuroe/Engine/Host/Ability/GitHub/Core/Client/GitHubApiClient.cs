using System.Text.Json;
using ErrorOr;

namespace Kuroe.Host.Ability.GitHub.Client;

/// <summary>以 GitHub App 安装身份访问 REST API 的客户端：先换取安装令牌，再带 Bearer 令牌发送请求。</summary>
public interface IGitHubApiClient
{
    /// <summary>发送一次需要安装身份的请求。</summary>
    Task<ErrorOr<GitHubApiResponse>> SendAsync(
        GitHubInstallation installation,
        string method,
        string path,
        string? body = null,
        CancellationToken cancellationToken = default);
}

/// <summary>一次请求关联的 GitHub 安装标识。</summary>
/// <param name="InstallationId">安装标识，未给出时取配置里的默认安装标识。</param>
public sealed record GitHubInstallation(long? InstallationId = null);

/// <summary>GitHub App 客户端：把安装令牌与 API 传输组合为可用的请求入口。</summary>
/// <param name="tokens">安装令牌提供方。</param>
/// <param name="transport">API 传输。</param>
public sealed class GitHubApiClient(
    IGitHubInstallationTokenProvider tokens,
    IGitHubApiTransport transport) : IGitHubApiClient
{
    /// <inheritdoc/>
    public async Task<ErrorOr<GitHubApiResponse>> SendAsync(
        GitHubInstallation installation,
        string method,
        string path,
        string? body = null,
        CancellationToken cancellationToken = default)
    {
        for (int attempt = 0; ; attempt++)
        {
            ErrorOr<string> token = await tokens.GetTokenAsync(installation.InstallationId, cancellationToken)
                .ConfigureAwait(false);
            if (token.IsError)
            {
                return token.ErrorsOrEmptyList;
            }

            ErrorOr<GitHubApiResponse> response = await transport.SendAsync(
                new GitHubApiRequest(method, path, token.Value, body),
                cancellationToken).ConfigureAwait(false);
            if (response.IsError)
            {
                return response.ErrorsOrEmptyList;
            }

            if (response.Value.StatusCode == 401 && attempt == 0)
            {
                tokens.Invalidate(installation.InstallationId);

                continue;
            }

            if (response.Value.StatusCode is < 200 or > 299)
            {
                string detail = response.Value.ErrorMessage();
                string message = detail.Length > 0
                    ? $"请求 {method} {path} 失败，状态码 {response.Value.StatusCode}：{detail}"
                    : $"请求 {method} {path} 失败，状态码 {response.Value.StatusCode}。";
                return [GitHubErrors.Api(response.Value.StatusCode, message)];
            }

            return response;
        }
    }
}

/// <summary>GitHub API 响应的 JSON 负载。</summary>
/// <param name="StatusCode">状态码。</param>
/// <param name="Body">原始 JSON 文本。</param>
public sealed record GitHubApiResponse(int StatusCode, string Body)
{
    private const int MaxErrorMessageChars = 200;

    /// <summary>正文是否为合法的 JSON 元素。</summary>
    public JsonElement? TryJson()
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(Body);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>响应正文里的错误说明：JSON 对象的 message 字段，没有时取截断后的正文。</summary>
    public string ErrorMessage()
    {
        if (TryJson() is { ValueKind: JsonValueKind.Object } json
            && json.TryGetProperty("message", out JsonElement message)
            && message.ValueKind == JsonValueKind.String
            && message.GetString() is { Length: > 0 } text)
        {
            return Truncate(text.Trim());
        }

        return Truncate(Body.Trim());
    }

    private static string Truncate(string text) =>
        text.Length <= MaxErrorMessageChars ? text : $"{text[..MaxErrorMessageChars]}…";
}
