using System.Text.Json;
using ErrorOr;

namespace Kuroe.Host.Ability.GitLab.Client;

/// <summary>以 GitLab 访问令牌访问 REST API 的客户端：先取令牌，再带 PRIVATE-TOKEN 发送请求。</summary>
public interface IGitLabApiClient
{
    /// <summary>发送一次需要访问令牌的请求。</summary>
    Task<ErrorOr<GitLabApiResponse>> SendAsync(
        string method,
        string path,
        string? body = null,
        CancellationToken cancellationToken = default);
}

/// <summary>GitLab 访问令牌提供方。</summary>
public interface IGitLabAccessTokenProvider
{
    /// <summary>取访问令牌，令牌缺失时给出认证错误。</summary>
    Task<ErrorOr<string>> GetTokenAsync(CancellationToken cancellationToken = default);
}

/// <summary>按启动时读出的令牌提供 GitLab 访问令牌。</summary>
/// <param name="token">访问令牌文本提供方。</param>
/// <param name="environmentName">令牌来自的环境变量名，用于错误说明。</param>
public sealed class GitLabAccessTokenProvider(
    Func<string?> token,
    string environmentName) : IGitLabAccessTokenProvider
{
    /// <inheritdoc/>
    public Task<ErrorOr<string>> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        string? value = token();
        return Task.FromResult(
            string.IsNullOrWhiteSpace(value)
                ? (ErrorOr<string>)[GitLabErrors.Auth($"缺少 GitLab 访问令牌，请设置环境变量 {environmentName}。")]
                : value);
    }
}

/// <summary>GitLab API 客户端：把访问令牌与 API 传输组合为可用的请求入口。</summary>
/// <param name="tokens">访问令牌提供方。</param>
/// <param name="transport">API 传输。</param>
public sealed class GitLabApiClient(
    IGitLabAccessTokenProvider tokens,
    IGitLabApiTransport transport) : IGitLabApiClient
{
    /// <inheritdoc/>
    public async Task<ErrorOr<GitLabApiResponse>> SendAsync(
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

        ErrorOr<GitLabApiResponse> response = await transport.SendAsync(
            new GitLabApiRequest(method, path, token.Value, body),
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
            return [GitLabErrors.Api(response.Value.StatusCode, message)];
        }

        return response;
    }
}

/// <summary>GitLab API 响应的 JSON 负载。</summary>
/// <param name="StatusCode">状态码。</param>
/// <param name="Body">原始 JSON 文本。</param>
public sealed record GitLabApiResponse(int StatusCode, string Body)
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

    /// <summary>响应正文里的错误说明：JSON 对象的 message 或 error 字段，没有时取截断后的正文。</summary>
    public string ErrorMessage()
    {
        if (TryJson() is { ValueKind: JsonValueKind.Object } json)
        {
            if (json.TryGetProperty("message", out JsonElement message)
                && message.ValueKind == JsonValueKind.String
                && message.GetString() is { Length: > 0 } text)
            {
                return Truncate(text.Trim());
            }

            if (json.TryGetProperty("error", out JsonElement errorText)
                && errorText.ValueKind == JsonValueKind.String
                && errorText.GetString() is { Length: > 0 } description)
            {
                return Truncate(description.Trim());
            }
        }

        return Truncate(Body.Trim());
    }

    private static string Truncate(string text) =>
        text.Length <= MaxErrorMessageChars ? text : $"{text[..MaxErrorMessageChars]}…";
}
