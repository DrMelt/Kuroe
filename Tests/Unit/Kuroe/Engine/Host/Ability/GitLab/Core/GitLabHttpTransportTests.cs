using System.Net;
using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitLab.Tests;

/// <summary>GitLab API 传输：请求头、地址拼接、超时与取消。</summary>
public sealed class GitLabHttpTransportTests
{
    [Fact(DisplayName = "请求带用户代理、令牌头与 JSON 接受头，站点根自动补 api/v4")]
    public async Task SendsHeadersAndNormalizesBaseAddress()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GitLabHttpTransport transport = new(new Uri("https://gitlab.example"), new HttpClient(handler));

        ErrorOr<GitLabApiResponse> response = await transport.SendAsync(
            new GitLabApiRequest("GET", "/projects/g%2Fr", "token"),
            TestContext.Current.CancellationToken);

        Assert.False(response.IsError);
        HttpRequestMessage sent = Assert.IsType<HttpRequestMessage>(handler.Request);
        Assert.Equal("https://gitlab.example/api/v4/projects/g%2Fr", sent.RequestUri?.ToString());
        Assert.Contains("token", sent.Headers.GetValues("PRIVATE-TOKEN"));
        Assert.Contains("Kuroe", sent.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.Contains(sent.Headers.Accept, value => value.MediaType == "application/json");
    }

    [Fact(DisplayName = "已带 api/v4 的基础地址不再追加前缀")]
    public async Task KeepsExplicitApiBaseAddress()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GitLabHttpTransport transport = new(new Uri("https://gitlab.example/api/v4"), new HttpClient(handler));

        await transport.SendAsync(new GitLabApiRequest("GET", "/projects/g%2Fr"), TestContext.Current.CancellationToken);

        Assert.Equal("https://gitlab.example/api/v4/projects/g%2Fr", handler.Request?.RequestUri?.ToString());
    }

    [Fact(DisplayName = "默认客户端不自动跟随重定向")]
    public void DefaultHandlerDoesNotFollowRedirects()
    {
        using SocketsHttpHandler handler = GitLabHttpTransport.CreateDefaultHandler();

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
        using GitLabHttpTransport transport = new(new Uri("https://gitlab.example/api/v4/"), new HttpClient(handler));

        ErrorOr<GitLabApiResponse> response = await transport.SendAsync(
            new GitLabApiRequest("GET", "/projects/g%2Fr", "token"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(GitLabErrorCodes.Api);
    }

    [Fact(DisplayName = "HttpClient 超时返回 API 错误")]
    public async Task TimeoutReturnsApiError()
    {
        RecordingHandler handler = new(_ => throw new TaskCanceledException("超时"));
        using GitLabHttpTransport transport = new(new Uri("https://gitlab.example/api/v4/"), new HttpClient(handler));

        ErrorOr<GitLabApiResponse> response = await transport.SendAsync(
            new GitLabApiRequest("GET", "/projects/g%2Fr"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(GitLabErrorCodes.Api);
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
        using GitLabHttpTransport transport = new(new Uri("https://gitlab.example/api/v4/"), new HttpClient(handler));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            transport.SendAsync(new GitLabApiRequest("GET", "/projects/g%2Fr"), source.Token));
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
