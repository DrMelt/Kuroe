using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;

namespace Kuroe.Console;

/// <summary>全屏终端的启动器：串起判定、目标选择、解析、装配客户端会话、连接、界面与收口，
/// 把每一步的失败映射为 stderr 输出与退出码；本地会话保留在会话管理器中，切换不中断任务，
/// 远程会话在切换时断开，只有关闭本地会话或退出程序才释放本地会话。</summary>
/// <param name="output">stderr 写出端口。</param>
/// <param name="interactive">终端能否读键盘，判定先于一切。</param>
/// <param name="resolveDirectory">工作目录解析端口。</param>
/// <param name="assembleLocal">本地会话装配工厂，解析成功且未指定远程地址时调用。</param>
/// <param name="recovery">启动恢复失败的输出端口。</param>
/// <param name="createShell">界面工厂，接收客户端会话、启动提示与会话管理端口，在连接之后才调用。</param>
/// <param name="createRemote">远程客户端会话工厂，地址校验通过后调用。</param>
/// <param name="chooseStartup">未给出工作目录与远程地址时的启动选择页，返回空表示取消启动。</param>
internal sealed class TuiLauncher(
    TuiOutput output,
    Func<bool> interactive,
    Func<string?, ErrorOr<KuroeWorkspaceLayout>> resolveDirectory,
    Func<KuroeWorkspaceLayout, KuroeSessionStartup> assembleLocal,
    TuiRecovery recovery,
    Func<IClientSession, IReadOnlyList<Error>, ITuiSessionManagement, ITuiShell> createShell,
    Func<Uri, IClientSession> createRemote,
    Func<TuiSessionTarget?> chooseStartup)
{
    /// <summary>进入全屏界面并给出退出码。</summary>
    /// <param name="workDirectory">工作目录。</param>
    /// <param name="remoteUrl">远程服务端地址，为空时使用本地代码核心。</param>
    public async Task<int> RunAsync(string? workDirectory, string? remoteUrl = null)
    {
        TuiSessionManager sessions = new(resolveDirectory, assembleLocal);
        TuiActiveSession? active = null;
        try
        {
            try
            {
                if (!interactive())
                {
                    output.Report([Error.Failure(
                        TuiErrorCodes.NotInteractive,
                        "需要可交互的终端，输入或输出被重定向。")]);

                    return ExitCodes.Failure;
                }

                ErrorOr<TuiSessionTarget?> initial = InitialTarget(workDirectory, remoteUrl);
                if (initial.IsError)
                {
                    output.Report(initial.ErrorsOrEmptyList);

                    return ExitCodes.Failure;
                }

                if (initial.Value is null)
                {
                    return ExitCodes.Success;
                }

                TuiTargetOpen opened = await OpenTargetAsync(sessions, initial.Value).ConfigureAwait(false);
                if (opened.Session is null)
                {
                    ReportFailure(opened);

                    return ExitCodes.Failure;
                }

                ReportStartup(opened);
                active = opened.Session;

                while (true)
                {
                    TuiShellRequest? request;
                    using (ITuiShell shell = createShell(active.Client, active.Notices, sessions))
                    {
                        request = shell.Run();
                    }

                    if (request is null)
                    {
                        return ExitCodes.Success;
                    }

                    if (request is TuiShellRequest.Switch switched)
                    {
                        TuiTargetOpen next = await OpenTargetAsync(sessions, switched.Target).ConfigureAwait(false);
                        if (next.Session is null)
                        {
                            active = active with { Notices = next.Notices };
                            continue;
                        }

                        ReportStartup(next);
                        TuiActiveSession previous = active;
                        active = next.Session;
                        if (previous.OwnsClient)
                        {
                            await previous.Client.DisposeAsync().ConfigureAwait(false);
                        }

                        continue;
                    }

                    if (request is TuiShellRequest.CloseLocal close)
                    {
                        bool closedCurrent = await sessions.CloseLocalAsync(close.WorkingDirectory).ConfigureAwait(false);
                        if (!closedCurrent)
                        {
                            continue;
                        }

                        active = null;
                        TuiSessionTarget? target = RemainingLocalTarget(sessions) ?? chooseStartup();
                        if (target is null)
                        {
                            return ExitCodes.Success;
                        }

                        TuiTargetOpen reopened = await OpenTargetAsync(sessions, target).ConfigureAwait(false);
                        if (reopened.Session is null)
                        {
                            ReportFailure(reopened);

                            return ExitCodes.Failure;
                        }

                        ReportStartup(reopened);
                        active = reopened.Session;
                    }
                }
            }
            catch (Exception ex)
            {
                output.Report([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);

                return ExitCodes.Failure;
            }
            finally
            {
                await ReleaseAsync(active, sessions).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            output.Report([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);

            return ExitCodes.Failure;
        }
    }

    /// <summary>释放当前远程会话与全部本地会话；任一释放失败时仍继续释放其余会话。</summary>
    private static async Task ReleaseAsync(TuiActiveSession? active, TuiSessionManager sessions)
    {
        Exception? failure = null;
        try
        {
            if (active is { OwnsClient: true } remote)
            {
                await remote.Client.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        try
        {
            await sessions.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            failure ??= ex;
        }

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>按启动参数与启动选择页确定首个目标；取消选择时为空，参数不合法时为错误。</summary>
    private ErrorOr<TuiSessionTarget?> InitialTarget(string? workDirectory, string? remoteUrl)
    {
        if (remoteUrl is { Length: > 0 })
        {
            return TuiRemoteAddress.Parse(remoteUrl) is null
                ? [TuiRemoteAddress.InvalidError(remoteUrl)]
                : new TuiSessionTarget.Server(remoteUrl);
        }

        if (workDirectory is not null)
        {
            return new TuiSessionTarget.LocalWorkspace(workDirectory);
        }

        return chooseStartup();
    }

    /// <summary>打开目标会话：本地目标由会话管理器装配或复用并设为当前，远程目标连接新客户端且不保留。</summary>
    /// <param name="sessions">本地会话管理器。</param>
    /// <param name="target">目标会话。</param>
    private async Task<TuiTargetOpen> OpenTargetAsync(TuiSessionManager sessions, TuiSessionTarget target)
    {
        switch (target)
        {
            case TuiSessionTarget.LocalWorkspace workspace:
                TuiLocalSessionOpen opened = await sessions.OpenAsync(workspace.WorkDirectory).ConfigureAwait(false);
                switch (opened)
                {
                    case TuiLocalSessionOpen.Rejected rejected:
                        return TuiTargetOpen.Failure(rejected.Errors, rejected.Warnings);
                    case TuiLocalSessionOpen.Failed failed:
                        return TuiTargetOpen.Failure(failed.Errors, []);
                    case TuiLocalSessionOpen.Opened current:
                        sessions.Activate(current.Session.WorkingDirectory);
                        IReadOnlyList<Error> notices = current.Created ? current.Session.Notices : [];

                        return TuiTargetOpen.Success(
                            new TuiActiveSession(
                                current.Session.Client,
                                false,
                                notices),
                            current.Created ? current.Session.Warnings : [],
                            current.Created ? current.Session.RecoveryFailures : []);
                }

                return TuiTargetOpen.Failure([Error.Failure(TuiErrorCodes.Internal, "会话目标不受支持。")], []);

            case TuiSessionTarget.Server server:
                return await OpenServerAsync(sessions, server).ConfigureAwait(false);

            default:
                return TuiTargetOpen.Failure([Error.Failure(TuiErrorCodes.Internal, "会话目标不受支持。")], []);
        }
    }

    /// <summary>校验远程地址并建立一次性远程客户端会话，连接失败立即释放。</summary>
    /// <param name="sessions">本地会话管理器。</param>
    /// <param name="server">远程目标。</param>
    private async Task<TuiTargetOpen> OpenServerAsync(TuiSessionManager sessions, TuiSessionTarget.Server server)
    {
        if (TuiRemoteAddress.Parse(server.RemoteUrl) is not { } address)
        {
            return TuiTargetOpen.Failure([TuiRemoteAddress.InvalidError(server.RemoteUrl)], []);
        }

        IClientSession client = createRemote(address);
        ErrorOr<ClientStartup> startup;
        try
        {
            startup = await client.ConnectAsync().ConfigureAwait(false);
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        if (startup.IsError)
        {
            await client.DisposeAsync().ConfigureAwait(false);

            return TuiTargetOpen.Failure(startup.ErrorsOrEmptyList, []);
        }

        sessions.Activate(null);
        IReadOnlyList<Error> notices = [.. startup.Value.Warnings, .. startup.Value.RecoveryFailures];

        return TuiTargetOpen.Success(
            new TuiActiveSession(client, true, notices),
            startup.Value.Warnings,
            startup.Value.RecoveryFailures);
    }

    /// <summary>关闭当前会话后进入下一个仍保留的本地会话；没有时为空。</summary>
    private static TuiSessionTarget.LocalWorkspace? RemainingLocalTarget(TuiSessionManager sessions)
    {
        IReadOnlyList<TuiSessionInfo> local = sessions.LocalSessions;

        return local.Count > 0 ? new TuiSessionTarget.LocalWorkspace(local[0].WorkingDirectory) : null;
    }

    /// <summary>把启动告警与恢复失败写到 stderr。</summary>
    private void ReportStartup(TuiTargetOpen opened)
    {
        output.Hint(opened.Warnings);
        recovery.Report(opened.RecoveryFailures);
    }

    /// <summary>把失败目标的告警与错误写到 stderr。</summary>
    private void ReportFailure(TuiTargetOpen opened)
    {
        output.Hint(opened.Warnings);
        recovery.Report(opened.RecoveryFailures);
        output.Report(opened.Errors);
    }

    /// <summary>当前界面持有的会话：客户端、是否由启动器释放与下一次界面的通知。</summary>
    /// <param name="Client">客户端会话。</param>
    /// <param name="OwnsClient">是否由启动器负责释放；本地会话由会话管理器释放。</param>
    /// <param name="Notices">进入下一个界面时送入通知区的启动提示或切换失败说明。</param>
    private sealed record TuiActiveSession(
        IClientSession Client,
        bool OwnsClient,
        IReadOnlyList<Error> Notices);

    /// <summary>打开目标的结果：成功时带会话，失败时带告警与错误。</summary>
    /// <param name="Session">打开成功的当前会话。</param>
    /// <param name="Warnings">启动告警。</param>
    /// <param name="RecoveryFailures">恢复失败。</param>
    /// <param name="Errors">失败错误。</param>
    private sealed record TuiTargetOpen(
        TuiActiveSession? Session,
        IReadOnlyList<Error> Warnings,
        IReadOnlyList<Error> RecoveryFailures,
        IReadOnlyList<Error> Errors)
    {
        /// <summary>失败时送入下一个界面的通知行。</summary>
        public IReadOnlyList<Error> Notices => [.. Warnings, .. RecoveryFailures, .. Errors];

        /// <summary>打开成功。</summary>
        /// <param name="session">当前会话。</param>
        /// <param name="warnings">启动告警。</param>
        /// <param name="recoveryFailures">恢复失败。</param>
        public static TuiTargetOpen Success(
            TuiActiveSession session,
            IReadOnlyList<Error> warnings,
            IReadOnlyList<Error> recoveryFailures) =>
            new(session, warnings, recoveryFailures, []);

        /// <summary>打开失败。</summary>
        /// <param name="errors">失败错误。</param>
        /// <param name="warnings">附带告警。</param>
        public static TuiTargetOpen Failure(IReadOnlyList<Error> errors, IReadOnlyList<Error> warnings) =>
            new(null, warnings, [], errors);
    }
}
