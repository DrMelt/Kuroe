using Microsoft.AspNetCore.Builder;
using ErrorOr;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kuroe.Transport.Http.Server.Tests;

/// <summary>网络接管的测试宿主：用进程内服务器挂上路由，提供指向它的客户端，并在释放时停止。</summary>
internal sealed class ServerHarness : IAsyncDisposable
{
    private readonly WebApplication _app;

    private ServerHarness(WebApplication app, HttpClient client, StubSession session)
    {
        _app = app;
        Client = client;
        Session = session;
    }

    /// <summary>指向进程内服务器的客户端。</summary>
    public HttpClient Client { get; }

    /// <summary>路由使用的会话替身。</summary>
    public StubSession Session { get; }

    /// <summary>按用例配置会话的替身并启动测试宿主。</summary>
    public static async Task<ServerHarness> StartAsync(
        StubSession? session = null,
        IReadOnlyList<Error>? warnings = null,
        IReadOnlyList<Error>? recoveryFailures = null)
    {
        StubSession used = session ?? new StubSession(ServerSnapshots.EmptyReport, []);
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        WebApplication app = builder.Build();
        ServerEndpoints.Configure(app, used, warnings ?? [], recoveryFailures ?? []);
        await app.StartAsync(TestContext.Current.CancellationToken);

        return new ServerHarness(app, app.GetTestClient(), used);
    }

    /// <summary>按 GET 发出请求并带上测试取消令牌。</summary>
    public Task<HttpResponseMessage> GetAsync(string path) =>
        Client.GetAsync(path, TestContext.Current.CancellationToken);

    /// <summary>按 POST 发出请求并带上测试取消令牌。</summary>
    public Task<HttpResponseMessage> PostAsync(string path, HttpContent content) =>
        Client.PostAsync(path, content, TestContext.Current.CancellationToken);

    /// <summary>按 PUT 发出请求并带上测试取消令牌。</summary>
    public Task<HttpResponseMessage> PutAsync(string path, HttpContent content) =>
        Client.PutAsync(path, content, TestContext.Current.CancellationToken);

    /// <summary>按 DELETE 发出请求并带上测试取消令牌。</summary>
    public Task<HttpResponseMessage> DeleteAsync(string path) =>
        Client.DeleteAsync(path, TestContext.Current.CancellationToken);

    /// <summary>按请求消息发送并带上测试取消令牌。</summary>
    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) =>
        Client.SendAsync(request, TestContext.Current.CancellationToken);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync(TestContext.Current.CancellationToken);
        await _app.DisposeAsync();
    }
}
