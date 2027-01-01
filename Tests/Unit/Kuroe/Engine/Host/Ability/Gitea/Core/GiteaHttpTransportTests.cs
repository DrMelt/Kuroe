using System.Net;
using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Gitea.Tests;

/// <summary>Gitea API 传输：请求头、地址拼接、超时与取消。</summary>
public sealed class GiteaHttpTransportTests
{
    [Fact(DisplayName = "请求带用户代理、Authorization token 头与 JSON 接受头，站点根自动补 api/v1")]
    public async Task SendsHeadersAndNormalizesBaseAddress()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GiteaHttpTransport transport = new(new Uri("https://gitea.example"), new HttpClient(handler));

        ErrorOr<GiteaApiResponse> response = await transport.SendAsync(
            new GiteaApiRequest("GET", "/repos/acme/app", "token"),
            TestContext.Current.CancellationToken);

        Assert.False(response.IsError);
        HttpRequestMessage sent = Assert.IsType<HttpRequestMessage>(handler.Request);
        Assert.Equal("https://gitea.example/api/v1/repos/acme/app", sent.RequestUri?.ToString());
        Assert.Equal("token token", sent.Headers.GetValues("Authorization").Single());
        Assert.Contains("Kuroe", sent.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.Contains(sent.Headers.Accept, value => value.MediaType == "application/json");
    }

    [Fact(DisplayName = "已带 api/v1 的基础地址不再追加前缀")]
    public async Task KeepsExplicitApiBaseAddress()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using GiteaHttpTransport transport = new(new Uri("https://gitea.example/api/v1"), new HttpClient(handler));

        await transport.SendAsync(new GiteaApiRequest("GET", "/repos/acme/app"), TestContext.Current.CancellationToken);

        Assert.Equal("https://gitea.example/api/v1/repos/acme/app", handler.Request?.RequestUri?.ToString());
    }

    [Fact(DisplayName = "默认客户端不自动跟随重定向")]
    public void DefaultHandlerDoesNotFollowRedirects()
    {
        using SocketsHttpHandler handler = GiteaHttpTransport.CreateDefaultHandler();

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
        using GiteaHttpTransport transport = new(new Uri("https://gitea.example/api/v1/"), new HttpClient(handler));

        ErrorOr<GiteaApiResponse> response = await transport.SendAsync(
            new GiteaApiRequest("GET", "/repos/acme/app", "token"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(GiteaErrorCodes.Api);
    }

    [Fact(DisplayName = "HttpClient 超时返回 API 错误")]
    public async Task TimeoutReturnsApiError()
    {
        RecordingHandler handler = new(_ => throw new TaskCanceledException("超时"));
        using GiteaHttpTransport transport = new(new Uri("https://gitea.example/api/v1/"), new HttpClient(handler));

        ErrorOr<GiteaApiResponse> response = await transport.SendAsync(
            new GiteaApiRequest("GET", "/repos/acme/app"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(GiteaErrorCodes.Api);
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
        using GiteaHttpTransport transport = new(new Uri("https://gitea.example/api/v1/"), new HttpClient(handler));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            transport.SendAsync(new GiteaApiRequest("GET", "/repos/acme/app"), source.Token));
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
