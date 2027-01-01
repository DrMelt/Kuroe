using System.Net;
using System.Text;
using System.Text.Json;
using ErrorOr;

namespace Kuroe.Host.Ability.Forgejo.Client;

/// <summary>Forgejo API 传输抽象，便于测试替换，不依赖具体 HTTP 实现。</summary>
public interface IForgejoApiTransport
{
    /// <summary>发送一次请求并返回状态码与正文。</summary>
    Task<ErrorOr<ForgejoApiResponse>> SendAsync(
        ForgejoApiRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>一次 Forgejo API 请求。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径，含查询串。</param>
/// <param name="Token">访问令牌，写入 Authorization 头。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record ForgejoApiRequest(string Method, string Path, string? Token = null, string? Body = null);

/// <summary>基于 HttpClient 的 Forgejo API 传输。基础地址取配置，路径拼在基础地址之后。</summary>
/// <param name="baseAddress">API 基础地址。</param>
/// <param name="client">可选的 HttpClient，未给出时新建默认客户端。</param>
public sealed class ForgejoHttpTransport(
    Uri baseAddress,
    HttpClient? client = null) : IForgejoApiTransport, IDisposable
{
    private const string UserAgent = "Kuroe";

    private readonly HttpClient _client = client ?? CreateDefaultClient();
    private readonly Uri _baseAddress = NormalizeBaseAddress(baseAddress);

    /// <inheritdoc/>
    public async Task<ErrorOr<ForgejoApiResponse>> SendAsync(
        ForgejoApiRequest request,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage message = new(new HttpMethod(request.Method), new Uri(_baseAddress, request.Path.TrimStart('/')));
        message.Headers.UserAgent.ParseAdd(UserAgent);
        message.Headers.Accept.ParseAdd("application/json");
        if (!string.IsNullOrEmpty(request.Token))
        {
            message.Headers.Add("Authorization", $"token {request.Token}");
        }

        if (request.Body is not null)
        {
            message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
        }

        try
        {
            using HttpResponseMessage response = await _client
                .SendAsync(message, cancellationToken)
                .ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found
                or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect)
            {
                return [ForgejoErrors.Api("Forgejo API 请求收到重定向，已拒绝跟随以保护访问令牌。")];
            }

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            return new ForgejoApiResponse((int)response.StatusCode, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return [ForgejoErrors.Api("Forgejo API 请求超时。")];
        }
        catch (HttpRequestException ex)
        {
            return [ForgejoErrors.Api($"Forgejo API 请求失败：{ex.Message}")];
        }
    }

    internal static SocketsHttpHandler CreateDefaultHandler() =>
        new()
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
        };

    private static HttpClient CreateDefaultClient() => new(CreateDefaultHandler());

    private static Uri NormalizeBaseAddress(Uri address)
    {
        string text = address.AbsoluteUri;
        if (!text.EndsWith('/'))
        {
            text += "/";
        }

        Uri normalized = new(text);

        return normalized.AbsolutePath is "/" or "" ? new Uri(normalized, "api/v1/") : normalized;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (client is null)
        {
            _client.Dispose();
        }
    }
}

/// <summary>Forgejo API 响应的 JSON 负载。</summary>
/// <param name="StatusCode">状态码。</param>
/// <param name="Body">原始 JSON 文本。</param>
public sealed record ForgejoApiResponse(int StatusCode, string Body)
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
