using System.Net;
using System.Net.Http.Headers;
using ErrorOr;

namespace Kuroe.Host.Ability.GitHub.Client;

/// <summary>基于 HttpClient 的 GitHub API 传输。基础地址取配置，路径拼在基础地址之后。</summary>
/// <param name="baseAddress">API 基础地址。</param>
/// <param name="client">可选的 HttpClient，未给出时新建默认客户端。</param>
public sealed class GitHubHttpTransport(
    Uri baseAddress,
    HttpClient? client = null) : IGitHubApiTransport, IDisposable
{
    private const string UserAgent = "Kuroe";
    private const string ApiVersion = "2022-11-28";

    private readonly HttpClient _client = client ?? CreateDefaultClient();
    private readonly Uri _baseAddress = EnsureTrailingSlash(baseAddress);

    /// <inheritdoc/>
    public async Task<ErrorOr<GitHubApiResponse>> SendAsync(
        GitHubApiRequest request,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage message = new(new HttpMethod(request.Method), new Uri(_baseAddress, request.Path.TrimStart('/')));
        message.Headers.UserAgent.ParseAdd(UserAgent);
        message.Headers.Accept.ParseAdd("application/vnd.github+json");
        message.Headers.Add("X-GitHub-Api-Version", ApiVersion);
        if (!string.IsNullOrEmpty(request.Token))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.Token);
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
                return [GitHubErrors.Api("GitHub API 请求收到重定向，已拒绝跟随以保护安装令牌。")];
            }

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            return new GitHubApiResponse((int)response.StatusCode, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return [GitHubErrors.Api("GitHub API 请求超时。")];
        }
        catch (HttpRequestException ex)
        {
            return [GitHubErrors.Api($"GitHub API 请求失败：{ex.Message}")];
        }
    }

    internal static SocketsHttpHandler CreateDefaultHandler() =>
        new()
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
        };

    private static HttpClient CreateDefaultClient() => new(CreateDefaultHandler());

    private static Uri EnsureTrailingSlash(Uri address) =>
        address.AbsoluteUri.EndsWith('/') ? address : new Uri($"{address.AbsoluteUri}/");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (client is null)
        {
            _client.Dispose();
        }
    }
}
