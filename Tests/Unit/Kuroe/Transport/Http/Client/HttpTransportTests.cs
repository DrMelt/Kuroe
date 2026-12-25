using System.Net;
using System.Text;
using ErrorOr;
using Kuroe.Transport.Contract;
using Xunit;

namespace Kuroe.Transport.Http.Client.Tests;

/// <summary>HTTP 传输：请求映射、错误应答与取消。</summary>
public sealed class HttpTransportTests
{
    [Fact(DisplayName = "请求按操作名映射到方法与路径并返回正文")]
    public async Task SendsRequestByOperation()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        await using HttpTransport transport = new(new Uri("http://localhost"), new HttpClient(handler));

        ErrorOr<TransportReply> reply = await transport.SendAsync(new TransportRequest("GET /api/tasks"), TestContext.Current.CancellationToken);

        Assert.False(reply.IsError);
        Assert.True(reply.Value.Succeeded);
        Assert.Equal(HttpMethod.Get, handler.Request!.Method);
        Assert.Equal("http://localhost/api/tasks", handler.Request.RequestUri!.ToString());
    }

    [Fact(DisplayName = "基础地址带路径前缀时请求路径保留前缀")]
    public async Task SendsRequestUnderBasePathPrefix()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        await using HttpTransport transport = new(new Uri("http://localhost/kuroe"), new HttpClient(handler));

        await transport.SendAsync(new TransportRequest("GET /api/tasks"), TestContext.Current.CancellationToken);

        Assert.Equal("http://localhost/kuroe/api/tasks", handler.Request!.RequestUri!.ToString());
    }


    [Fact(DisplayName = "普通请求不改写连接状态")]
    public async Task RequestsDoNotChangeConnectionState()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        await using HttpTransport transport = new(new Uri("http://localhost"), new HttpClient(handler));
        List<TransportConnectionChange> changes = [];
        transport.ConnectionChanged += changes.Add;

        await transport.SendAsync(new TransportRequest("GET /api/tasks"), TestContext.Current.CancellationToken);
        await transport.SendAsync(new TransportRequest("GET /api/tasks"), TestContext.Current.CancellationToken);

        Assert.Equal(TransportConnectionState.Disconnected, transport.Connection);
        Assert.Empty(changes);
    }

    [Fact(DisplayName = "事件流重连间隔逐次翻倍并封顶")]
    public void ReconnectDelayDoublesAndCaps()
    {
        Assert.Equal(TimeSpan.FromSeconds(2), HttpTransport.NextReconnectDelay(TimeSpan.FromSeconds(1)));
        Assert.Equal(TimeSpan.FromSeconds(16), HttpTransport.NextReconnectDelay(TimeSpan.FromSeconds(8)));
        Assert.Equal(TimeSpan.FromSeconds(30), HttpTransport.NextReconnectDelay(TimeSpan.FromSeconds(16)));
        Assert.Equal(TimeSpan.FromSeconds(30), HttpTransport.NextReconnectDelay(TimeSpan.FromSeconds(30)));
    }

    [Fact(DisplayName = "非成功状态返回失败应答并携带错误体")]
    public async Task NonSuccessReturnsFailureReply()
    {
        RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("{\"errors\":[]}", Encoding.UTF8, "application/json"),
        });
        await using HttpTransport transport = new(new Uri("http://localhost"), new HttpClient(handler));

        ErrorOr<TransportReply> reply = await transport.SendAsync(new TransportRequest("GET /api/tasks/1"), TestContext.Current.CancellationToken);

        Assert.False(reply.IsError);
        Assert.False(reply.Value.Succeeded);
        Assert.Contains("errors", reply.Value.Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非法操作名返回传输错误")]
    public async Task InvalidOperationReturnsError()
    {
        await using HttpTransport transport = new(new Uri("http://localhost"), new HttpClient(new RecordingHandler()));

        ErrorOr<TransportReply> reply = await transport.SendAsync(new TransportRequest("坏操作"), TestContext.Current.CancellationToken);

        Assert.True(reply.IsError);
        Assert.Equal(TransportErrorCodes.Invalid, Assert.Single(reply.Errors).Code);
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage>? respond = null) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;

            return Task.FromResult(respond?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
