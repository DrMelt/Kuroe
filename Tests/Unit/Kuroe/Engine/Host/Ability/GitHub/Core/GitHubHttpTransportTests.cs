using System.Net;
using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitHub.Tests;

/// <summary>GitHub API 传输：请求头、地址拼接、超时与取消。</summary>
public sealed class GitHubHttpTransportTests
{
    [Fact(DisplayName = "请求带用户代理、JSON 接受头与令牌，基础地址无斜杠时路径仍正确拼接")]
    public async Task SendsHeadersAndJoinsPath()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GitHubHttpTransport transport = new(new Uri("https://api.github.example"), new HttpClient(handler));

        ErrorOr<GitHubApiResponse> response = await transport.SendAsync(
            new GitHubApiRequest("GET", "/repos/o/r", "token"),
            TestContext.Current.CancellationToken);

        Assert.False(response.IsError);
        HttpRequestMessage sent = Assert.IsType<HttpRequestMessage>(handler.Request);
        Assert.Equal("https://api.github.example/repos/o/r", sent.RequestUri?.ToString());
        Assert.Equal("Bearer", sent.Headers.Authorization?.Scheme);
        Assert.Equal("token", sent.Headers.Authorization?.Parameter);
        Assert.Contains("Kuroe", sent.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.Contains(sent.Headers.Accept, value => value.MediaType == "application/vnd.github+json");
    }

    [Fact(DisplayName = "默认客户端不自动跟随重定向")]
    public void DefaultHandlerDoesNotFollowRedirects()
    {
        using SocketsHttpHandler handler = GitHubHttpTransport.CreateDefaultHandler();

        Assert.False(handler.AllowAutoRedirect);
    }

    [Fact(DisplayName = "收到重定向响应返回 API 错误且不返回正文")]
    public async Task RedirectResponseReturnsApiError()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.Found)
        {
            Headers = { Location = new Uri("https://other.example/leak") },
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GitHubHttpTransport transport = new(new Uri("https://api.github.example/"), new HttpClient(handler));

        ErrorOr<GitHubApiResponse> response = await transport.SendAsync(
            new GitHubApiRequest("GET", "/repos/o/r", "token"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(GitHubErrorCodes.Api);
    }

    [Fact(DisplayName = "请求带 API 版本头")]
    public async Task SendsApiVersionHeader()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GitHubHttpTransport transport = new(new Uri("https://api.github.example/"), new HttpClient(handler));

        await transport.SendAsync(new GitHubApiRequest("GET", "/repos/o/r"), TestContext.Current.CancellationToken);

        Assert.Contains("2022-11-28", handler.Request?.Headers.GetValues("X-GitHub-Api-Version") ?? []);
    }

    [Fact(DisplayName = "HttpClient 超时返回 API 错误")]
    public async Task TimeoutReturnsApiError()
    {
        RecordingHandler handler = new(_ => throw new TaskCanceledException("超时"));
        using GitHubHttpTransport transport = new(new Uri("https://api.github.example/"), new HttpClient(handler));

        ErrorOr<GitHubApiResponse> response = await transport.SendAsync(
            new GitHubApiRequest("GET", "/repos/o/r"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(GitHubErrorCodes.Api);
    }

    [Fact(DisplayName = "调用方取消时原样抛出取消异常")]
    public async Task CallerCancellationIsRethrown()
    {
        using CancellationTokenSource source = new();
        RecordingHandler handler = new(_ =>
        {
            source.Cancel();
            throw new OperationCanceledException(source.Token);
        });
        using GitHubHttpTransport transport = new(new Uri("https://api.github.example/"), new HttpClient(handler));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            transport.SendAsync(new GitHubApiRequest("GET", "/repos/o/r"), source.Token));
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;

            return Task.FromResult(respond(request));
        }
    }
}
