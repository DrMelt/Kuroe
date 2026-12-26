using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Transport.Client.Local;

namespace Kuroe.Console;

/// <summary>本地会话记录：工作目录、客户端会话与首次连接给出的启动提示。</summary>
internal sealed record TuiLocalSession(
    string WorkingDirectory,
    IClientSession Client,
    IReadOnlyList<Error> Warnings,
    IReadOnlyList<Error> RecoveryFailures)
{
    /// <summary>启动告警与恢复失败，进入通知区时合并为一份列表。</summary>
    public IReadOnlyList<Error> Notices => [.. Warnings, .. RecoveryFailures];
}

/// <summary>打开本地工作目录会话的结果：复用或新建、装配被拒或启动失败。</summary>
internal abstract record TuiLocalSessionOpen
{
    /// <summary>会话可用；新建时创建并连接，复用时不需要重新装配与恢复。</summary>
    /// <param name="Session">本地会话记录。</param>
    /// <param name="Created">本次是否新建了会话。</param>
    public sealed record Opened(TuiLocalSession Session, bool Created) : TuiLocalSessionOpen;

    /// <summary>流程装配被拒，未建立会话。</summary>
    /// <param name="Warnings">装配期告警。</param>
    /// <param name="Errors">装配失败错误。</param>
    public sealed record Rejected(IReadOnlyList<Error> Warnings, IReadOnlyList<Error> Errors) : TuiLocalSessionOpen;

    /// <summary>目录解析或连接失败，未建立会话。</summary>
    /// <param name="Errors">失败错误。</param>
    public sealed record Failed(IReadOnlyList<Error> Errors) : TuiLocalSessionOpen;
}

/// <summary>本地会话管理的只读视图：工作目录、连接状态与是否为当前会话。</summary>
/// <param name="WorkingDirectory">规范化后的工作目录。</param>
/// <param name="Connection">客户端连接状态。</param>
/// <param name="Current">是否为当前界面正在使用的会话。</param>
internal sealed record TuiSessionInfo(
    string WorkingDirectory,
    ClientConnectionState Connection,
    bool Current);

/// <summary>控制台界面可用的本地会话管理端口：列出本地会话并关闭指定会话。</summary>
internal interface ITuiSessionManagement
{
    /// <summary>当前保留的本地会话，按打开顺序。</summary>
    IReadOnlyList<TuiSessionInfo> LocalSessions { get; }

    /// <summary>关闭指定工作目录的本地会话并释放其任务租约；返回关闭的是否为当前会话。</summary>
    /// <param name="workingDirectory">工作目录。</param>
    Task<bool> CloseLocalAsync(string workingDirectory);
}

/// <summary>本地会话的长期持有者：按规范化工作目录复用同一客户端会话，
/// 切换工作目录时保留原会话继续运行，关闭会话或退出程序时才释放并中断任务。</summary>
internal sealed class TuiSessionManager(
    Func<string?, ErrorOr<KuroeWorkspaceLayout>> resolveDirectory,
    Func<KuroeWorkspaceLayout, KuroeSessionStartup> assembleLocal) : ITuiSessionManagement, IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _opening = new(1, 1);
    private readonly Dictionary<string, TuiLocalSession> _sessions = new(KuroeWorkspaces.Comparer);
    private readonly List<string> _order = [];
    private string? _activeKey;

    /// <inheritdoc/>
    public IReadOnlyList<TuiSessionInfo> LocalSessions
    {
        get
        {
            lock (_gate)
            {
                return [.. _order.Select(key => _sessions[key]).Select(session => new TuiSessionInfo(
                    session.WorkingDirectory,
                    session.Client.Connection,
                    string.Equals(session.WorkingDirectory, _activeKey, KuroeWorkspaces.Comparison)))];
            }
        }
    }

    /// <summary>标记当前界面使用的本地会话；切换到远程会话时为空。</summary>
    /// <param name="workingDirectory">当前本地工作目录，没有本地会话时为空。</param>
    public void Activate(string? workingDirectory)
    {
        lock (_gate)
        {
            _activeKey = workingDirectory is null ? null : KeyOf(workingDirectory);
        }
    }

    /// <summary>打开或复用本地工作目录会话；复用时不重新装配、不重新恢复、不重复获取租约。</summary>
    /// <param name="workDirectory">工作目录，空白时使用进程当前目录。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<TuiLocalSessionOpen> OpenAsync(
        string? workDirectory,
        CancellationToken cancellationToken = default)
    {
        ErrorOr<KuroeWorkspaceLayout> paths = resolveDirectory(workDirectory);
        if (paths.IsError)
        {
            return new TuiLocalSessionOpen.Failed(paths.ErrorsOrEmptyList);
        }

        string key = KeyOf(paths.Value.WorkingDirectory);
        await _opening.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_gate)
            {
                if (_sessions.TryGetValue(key, out TuiLocalSession? existing))
                {
                    return new TuiLocalSessionOpen.Opened(existing, false);
                }
            }

            KuroeSessionStartup startup = assembleLocal(paths.Value);
            if (startup is KuroeSessionStartup.Rejected rejected)
            {
                return new TuiLocalSessionOpen.Rejected(rejected.Warnings, rejected.Errors);
            }

            var started = (KuroeSessionStartup.Started)startup;
            LocalKuroeClientSession client = new(started.Session, started.Warnings);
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

                return new TuiLocalSessionOpen.Failed(connected.ErrorsOrEmptyList);
            }

            TuiLocalSession session = new(
                key,
                client,
                connected.Value.Warnings,
                connected.Value.RecoveryFailures);
            lock (_gate)
            {
                _sessions[key] = session;
                _order.Add(key);
            }

            return new TuiLocalSessionOpen.Opened(session, true);
        }
        finally
        {
            _opening.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<bool> CloseLocalAsync(string workingDirectory)
    {
        TuiLocalSession? removed;
        bool wasActive = false;
        lock (_gate)
        {
            string key = KeyOf(workingDirectory);
            if (!_sessions.Remove(key, out removed))
            {
                return false;
            }

            _order.Remove(removed.WorkingDirectory);
            if (string.Equals(_activeKey, removed.WorkingDirectory, KuroeWorkspaces.Comparison))
            {
                _activeKey = null;
                wasActive = true;
            }
        }

        await removed.Client.DisposeAsync().ConfigureAwait(false);

        return wasActive;
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        TuiLocalSession[] sessions;
        lock (_gate)
        {
            sessions = [.. _order.Select(key => _sessions[key])];
            _sessions.Clear();
            _order.Clear();
            _activeKey = null;
        }

        Exception? failure = null;
        foreach (TuiLocalSession session in sessions)
        {
            try
            {
                await session.Client.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                failure ??= ex;
            }
        }

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>规范化工作目录键：去掉完整路径末尾的分隔符，根目录保持不变。</summary>
    private static string KeyOf(string workingDirectory) => KuroeWorkspaces.KeyOf(workingDirectory);
}
