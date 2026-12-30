using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Kuroe.Transport.Client.Contract;
using Xunit;

using Kuroe.EventGateway.Hosting;
namespace Kuroe.EventGateway.Tests;

/// <summary>事件入口会话工厂：本地装配拒绝与远端连接失败的处理。</summary>
public sealed class GatewaySessionFactoryTests
{
    private static readonly KuroeWorkspaceLayout Paths = KuroeWorkspaces.At(
        FixedTestRoot.Of("gateway-session-factory-tests"));

    [Fact(DisplayName = "本地会话装配被拒时返回拒绝并带上告警与错误")]
    public async Task RejectedLocalAssemblyIsReturned()
    {
        GatewaySessionFactory factory = new(
            (_, _) => new KuroeSessionStartup.Rejected(
                [Error.Validation("Stub.Warning", "流程告警。")],
                [Error.Validation("Stub.FlowAssembly", "流程装配失败。")]),
            _ => throw new NotSupportedException());

        GatewaySessionOpen opened = await factory.OpenLocalAsync(
            Paths,
            Path.Combine(Paths.WorkingDirectory, "source"),
            TestContext.Current.CancellationToken);

        GatewaySessionOpen.Rejected rejected = Assert.IsType<GatewaySessionOpen.Rejected>(opened);
        Assert.Single(rejected.Warnings);
        Assert.Single(rejected.Errors);
    }

    [Fact(DisplayName = "远端会话连接失败时释放会话并返回失败")]
    public async Task RemoteConnectionFailureDisposesSession()
    {
        StubClientSession session = new()
        {
            ConnectResult = [Error.Failure("Transport.Connection", "连接被拒绝")],
        };
        GatewaySessionFactory factory = new(
            (_, _) => throw new NotSupportedException(),
            _ => session);

        GatewaySessionOpen opened = await factory.OpenRemoteAsync(
            new Uri("http://127.0.0.1:9680"),
            TestContext.Current.CancellationToken);

        GatewaySessionOpen.Failed failed = Assert.IsType<GatewaySessionOpen.Failed>(opened);
        Assert.Single(failed.Errors);
        Assert.True(session.Disposed);
    }

    [Fact(DisplayName = "远端会话连接成功时返回可用会话")]
    public async Task RemoteConnectionReturnsOpenedSession()
    {
        StubClientSession session = new()
        {
            ConnectResult = new ClientStartup(
                new StartupSummary("示例模型", 0, 0, 1, 0),
                [],
                [],
                DateTimeOffset.UnixEpoch),
        };
        GatewaySessionFactory factory = new(
            (_, _) => throw new NotSupportedException(),
            address =>
            {
                Assert.Equal(new Uri("http://127.0.0.1:9680"), address);

                return session;
            });

        GatewaySessionOpen opened = await factory.OpenRemoteAsync(
            new Uri("http://127.0.0.1:9680"),
            TestContext.Current.CancellationToken);

        GatewaySessionOpen.Opened connected = Assert.IsType<GatewaySessionOpen.Opened>(opened);
        Assert.Same(session, connected.Session);
        Assert.False(session.Disposed);
    }
}
