using System.Net;
using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Forgejo.Tests;

/// <summary>Forgejo API 传输：请求头、地址拼接、超时与取消。</summary>
public sealed class ForgejoHttpTransportTests
{
    [Fact(DisplayName = "请求带用户代理、Authorization token 头与 JSON 接受头，站点根自动补 api/v1")]
    public async Task SendsHeadersAndNormalizesBaseAddress()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        using ForgejoHttpTransport transport = new(new Uri("https://forgejo.example"), new HttpClient(handler));

        ErrorOr<ForgejoApiResponse> response = await transport.SendAsync(
            new ForgejoApiRequest("GET", "/repos/acme/app", "token"),
            TestContext.Current.CancellationToken);

        Assert.False(response.IsError);
        HttpRequestMessage sent = Assert.IsType<HttpRequestMessage>(handler.Request);
        Assert.Equal("https://forgejo.example/api/v1/repos/acme/app", sent.RequestUri?.ToString());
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
        using ForgejoHttpTransport transport = new(new Uri("https://forgejo.example/api/v1"), new HttpClient(handler));

        await transport.SendAsync(new ForgejoApiRequest("GET", "/repos/acme/app"), TestContext.Current.CancellationToken);

        Assert.Equal("https://forgejo.example/api/v1/repos/acme/app", handler.Request?.RequestUri?.ToString());
    }

    [Fact(DisplayName = "默认客户端不自动跟随重定向")]
    public void DefaultHandlerDoesNotFollowRedirects()
    {
        using SocketsHttpHandler handler = ForgejoHttpTransport.CreateDefaultHandler();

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
        using ForgejoHttpTransport transport = new(new Uri("https://forgejo.example/api/v1/"), new HttpClient(handler));

        ErrorOr<ForgejoApiResponse> response = await transport.SendAsync(
            new ForgejoApiRequest("GET", "/repos/acme/app", "token"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(ForgejoErrorCodes.Api);
    }

    [Fact(DisplayName = "HttpClient 超时返回 API 错误")]
    public async Task TimeoutReturnsApiError()
    {
        RecordingHandler handler = new(_ => throw new TaskCanceledException("超时"));
        using ForgejoHttpTransport transport = new(new Uri("https://forgejo.example/api/v1/"), new HttpClient(handler));

        ErrorOr<ForgejoApiResponse> response = await transport.SendAsync(
            new ForgejoApiRequest("GET", "/repos/acme/app"),
            TestContext.Current.CancellationToken);

        response.AssertErrorCode(ForgejoErrorCodes.Api);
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
        using ForgejoHttpTransport transport = new(new Uri("https://forgejo.example/api/v1/"), new HttpClient(handler));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            transport.SendAsync(new ForgejoApiRequest("GET", "/repos/acme/app"), source.Token));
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
