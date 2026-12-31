using System.Net;
using ErrorOr;

namespace Kuroe.Host.Ability.GitLab.Client;

/// <summary>GitLab API 传输抽象，便于测试替换，不依赖具体 HTTP 实现。</summary>
public interface IGitLabApiTransport
{
    /// <summary>发送一次请求并返回状态码与正文。</summary>
    Task<ErrorOr<GitLabApiResponse>> SendAsync(
        GitLabApiRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>一次 GitLab API 请求。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径，含查询串。</param>
/// <param name="Token">访问令牌，写入 PRIVATE-TOKEN 头。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record GitLabApiRequest(string Method, string Path, string? Token = null, string? Body = null);

/// <summary>基于 HttpClient 的 GitLab API 传输。基础地址取配置，路径拼在基础地址之后。</summary>
/// <param name="baseAddress">API 基础地址。</param>
/// <param name="client">可选的 HttpClient，未给出时新建默认客户端。</param>
public sealed class GitLabHttpTransport(
    Uri baseAddress,
    HttpClient? client = null) : IGitLabApiTransport, IDisposable
{
    private const string UserAgent = "Kuroe";

    private readonly HttpClient _client = client ?? CreateDefaultClient();
    private readonly Uri _baseAddress = NormalizeBaseAddress(baseAddress);

    /// <inheritdoc/>
    public async Task<ErrorOr<GitLabApiResponse>> SendAsync(
        GitLabApiRequest request,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage message = new(new HttpMethod(request.Method), new Uri(_baseAddress, request.Path.TrimStart('/')));
        message.Headers.UserAgent.ParseAdd(UserAgent);
        message.Headers.Accept.ParseAdd("application/json");
        if (!string.IsNullOrEmpty(request.Token))
        {
            message.Headers.Add("PRIVATE-TOKEN", request.Token);
        }

        if (request.Body is not null)
        {
            message.Content = new StringContent(request.Body, System.Text.Encoding.UTF8, "application/json");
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
                return [GitLabErrors.Api("GitLab API 请求收到重定向，已拒绝跟随以保护访问令牌。")];
            }

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            return new GitLabApiResponse((int)response.StatusCode, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return [GitLabErrors.Api("GitLab API 请求超时。")];
        }
        catch (HttpRequestException ex)
        {
            return [GitLabErrors.Api($"GitLab API 请求失败：{ex.Message}")];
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
        return normalized.AbsolutePath == "/" ? new Uri(normalized, "api/v4/") : normalized;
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
