using Kuroe.Transport.Http.Protocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kuroe.Transport.Http.Client.Tests;

/// <summary>测试用服务端宿主：用最小 HTTP 端点模拟握手与任务列表。</summary>
internal sealed class TestServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly HttpClient _owned;

    private TestServer(WebApplication app)
    {
        _app = app;
        _owned = app.GetTestClient();
        Client = _owned;
    }

    public HttpClient Client { get; }

    public static Uri BaseAddress => new("http://localhost");

    public static async Task<TestServer> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        WebApplication app = builder.Build();
        app.MapGet("/api/handshake", async context =>
        {
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                $"{{\"version\":\"{ProtocolOperations.Version}\",\"serverTime\":0,\"model\":\"示例模型\",\"providers\":1,\"models\":1,\"flows\":1,\"tools\":1,\"warnings\":[],\"recoveryFailures\":[]}}");
        });
        app.MapGet("/api/tasks", async context =>
        {
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("[]");
        });
        app.MapGet("/api/events", async context =>
        {
            context.Response.ContentType = "text/event-stream";
            await context.Response.WriteAsync("id: 1\nevent: ready\ndata: {}\n\n");
            await context.Response.Body.FlushAsync();
            try
            {
                await Task.Delay(Timeout.Infinite, context.RequestAborted);
            }
            catch (OperationCanceledException)
            {
            }
        });
        await app.StartAsync(TestContext.Current.CancellationToken);

        return new TestServer(app);
    }

    public async ValueTask DisposeAsync()
    {
        _owned.Dispose();
        await _app.StopAsync(TestContext.Current.CancellationToken);
        await _app.DisposeAsync();
    }
}
