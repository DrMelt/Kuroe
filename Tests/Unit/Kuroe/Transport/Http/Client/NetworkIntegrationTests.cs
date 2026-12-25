using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Transport.Http.Client.Tests;

/// <summary>网络客户端连接真实服务端宿主的握手、任务读取与事件流。</summary>
public sealed class NetworkIntegrationTests
{
    [Fact(DisplayName = "网络客户端握手并读取任务列表")]
    public async Task NetworkClientConnectsToServer()
    {
        await using TestServer server = await TestServer.StartAsync();
        await using KuroeNetworkClientSession client = new(
            new HttpTransport(TestServer.BaseAddress, server.Client));

        ErrorOr<ClientStartup> startup = await client.ConnectAsync(TestContext.Current.CancellationToken);
        ErrorOr<IReadOnlyList<TaskSummary>> tasks = await client.Tasks.SummariesAsync(TestContext.Current.CancellationToken);

        Assert.False(startup.IsError, startup.IsError ? string.Join(';', startup.Errors.Select(e => e.Description)) : null);
        Assert.Equal("示例模型", startup.Value.Summary.Model);
        Assert.False(tasks.IsError);
        Assert.Empty(tasks.Value);
        Assert.Equal(ClientConnectionState.Connected, client.Connection);
    }
}
