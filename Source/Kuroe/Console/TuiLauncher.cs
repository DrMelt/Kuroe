using ErrorOr;
using Kuroe.Host.Composition.Configuration.Files;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;

namespace Kuroe.Console;

/// <summary>全屏终端的启动器：串起判定、解析、装配、恢复、界面与收口，把每一步的失败映射为 stderr 输出与退出码。
/// 它不构造真实终端，也不持有文件系统细节。</summary>
/// <param name="output">stderr 写出端口。</param>
/// <param name="interactive">终端能否读键盘，判定先于一切。</param>
/// <param name="resolveDirectory">工作目录解析端口。</param>
/// <param name="assemble">会话装配工厂，解析成功后才调用。</param>
/// <param name="recovery">恢复报告的输出端口。</param>
/// <param name="createShell">界面工厂，接收会话与启动提示，在恢复之后才调用。</param>
internal sealed class TuiLauncher(
    TuiOutput output,
    Func<bool> interactive,
    Func<string?, ErrorOr<KuroePaths>> resolveDirectory,
    Func<KuroePaths, TuiStartup> assemble,
    TuiRecovery recovery,
    Func<ITuiSession, IReadOnlyList<Error>, ITuiShell> createShell)
{
    /// <summary>进入全屏界面并给出退出码。</summary>
    public async Task<int> RunAsync(string? workDirectory)
    {
        try
        {
            // 全屏界面要读键盘，不可交互时直接拒绝，不解析工作目录也不装配
            if (!interactive())
            {
                output.Report([Error.Failure(
                    TuiErrorCodes.NotInteractive,
                    "需要可交互的终端，输入或输出被重定向。")]);

                return ExitCodes.Failure;
            }

            ErrorOr<KuroePaths> paths = resolveDirectory(workDirectory);
            if (paths.IsError)
            {
                output.Report(paths.ErrorsOrEmptyList);

                return ExitCodes.Failure;
            }

            TuiStartup startup = assemble(paths.Value);
            if (startup is TuiStartup.Rejected rejected)
            {
                output.Hint(rejected.Warnings);
                output.Report(rejected.Errors);

                return ExitCodes.Failure;
            }

            var started = (TuiStartup.Started)startup;
            output.Hint(started.Warnings);

            return await RunInterfaceAsync(started.Session, started.Warnings).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            output.Report([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);

            return ExitCodes.Failure;
        }
    }

    /// <summary>恢复报告逐条报错后进入界面，启动提示与恢复错误交给界面通知区，界面结束后收口。</summary>
    private async Task<int> RunInterfaceAsync(ITuiSession session, IReadOnlyList<Error> warnings)
    {
        await using (session.ConfigureAwait(false))
        {
            TaskLoadReport report = session.Restore();
            recovery.Report(report);
            IReadOnlyList<Error> notices =
            [
                .. warnings,
                .. report.Failures.SelectMany(failure => failure.Errors),
            ];

            using ITuiShell shell = createShell(session, notices);
            shell.Run();
        }

        return ExitCodes.Success;
    }
}