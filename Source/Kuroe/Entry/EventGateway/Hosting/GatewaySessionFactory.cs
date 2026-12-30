using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Transport.Client.Local;

namespace Kuroe.EventGateway.Hosting;

/// <summary>事件入口的客户端会话装配结果：可用、装配被拒或连接失败。</summary>
internal abstract record GatewaySessionOpen
{
    /// <summary>会话可用。</summary>
    /// <param name="Session">客户端会话，生命周期由使用方持有。</param>
    /// <param name="Warnings">启动告警。</param>
    /// <param name="RecoveryFailures">恢复失败说明，不阻断运行。</param>
    public sealed record Opened(
        IClientSession Session,
        IReadOnlyList<Error> Warnings,
        IReadOnlyList<Error> RecoveryFailures) : GatewaySessionOpen;

    /// <summary>本地会话装配被拒。</summary>
    /// <param name="Warnings">装配期告警。</param>
    /// <param name="Errors">装配失败错误。</param>
    public sealed record Rejected(IReadOnlyList<Error> Warnings, IReadOnlyList<Error> Errors) : GatewaySessionOpen;

    /// <summary>会话连接失败。</summary>
    /// <param name="Errors">连接错误。</param>
    public sealed record Failed(IReadOnlyList<Error> Errors) : GatewaySessionOpen;
}

/// <summary>事件入口的客户端会话工厂：默认在进程内装配本地工作目录会话，给出远端地址时连接 Kuroe.Server。</summary>
internal sealed class GatewaySessionFactory(
    Func<KuroeWorkspaceLayout, string, KuroeSessionStartup> assembleLocal,
    Func<Uri, IClientSession> createRemote)
{
    /// <summary>在进程内装配本地工作目录会话并完成恢复。</summary>
    public async Task<GatewaySessionOpen> OpenLocalAsync(
        KuroeWorkspaceLayout paths,
        string sourceDirectory,
        CancellationToken cancellationToken = default)
    {
        KuroeSessionStartup startup = assembleLocal(paths, sourceDirectory);
        if (startup is KuroeSessionStartup.Rejected rejected)
        {
            return new GatewaySessionOpen.Rejected(rejected.Warnings, rejected.Errors);
        }

        KuroeSessionStartup.Started started = (KuroeSessionStartup.Started)startup;
        LocalKuroeClientSession client = new(started.Session, started.Warnings);

        return await ConnectAsync(client, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>经网络客户端连接远端 Kuroe.Server 并完成握手与恢复。</summary>
    public async Task<GatewaySessionOpen> OpenRemoteAsync(
        Uri address,
        CancellationToken cancellationToken = default)
    {
        IClientSession client = createRemote(address);

        return await ConnectAsync(client, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<GatewaySessionOpen> ConnectAsync(
        IClientSession client,
        CancellationToken cancellationToken)
    {
        ErrorOr<ClientStartup> connected;
        try
        {
            connected = await client.ConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        if (connected.IsError)
        {
            await client.DisposeAsync().ConfigureAwait(false);

            return new GatewaySessionOpen.Failed(connected.ErrorsOrEmptyList);
        }

        return new GatewaySessionOpen.Opened(
            client,
            connected.Value.Warnings,
            connected.Value.RecoveryFailures);
    }
}