using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Http.Server;

namespace Kuroe.Server;

/// <summary>网络接口的启动器：串起解析、装配、恢复、服务与收口，把每一步的失败映射为 stderr 输出与退出码。</summary>
/// <param name="output">stderr 写出端口。</param>
/// <param name="resolveDirectory">工作目录解析端口。</param>
/// <param name="assemble">会话装配工厂，接收解析后的路径与日志文件，解析成功后才调用。</param>
/// <param name="serve">在会话上运行网络接口，接收日志文件，直到停止。</param>
internal sealed class ServerLauncher(
    ServerOutput output,
    Func<string?, ErrorOr<KuroeWorkspaceLayout>> resolveDirectory,
    Func<KuroeWorkspaceLayout, ServerLogFile, KuroeSessionStartup> assemble,
    Func<IKuroeSession, string, IReadOnlyList<Error>, IReadOnlyList<Error>, ServerLogFile, Task<int>> serve)
{
    /// <summary>解析工作目录、装配会话、恢复任务与对话、运行网络接口，并在退出时收口。</summary>
    public async Task<int> RunAsync(string? workDirectory, string url)
    {
        try
        {
            ErrorOr<KuroeWorkspaceLayout> paths = resolveDirectory(workDirectory);
            if (paths.IsError)
            {
                output.Report(paths.ErrorsOrEmptyList);

                return ExitCodes.Failure;
            }

            ServerLogFile logFile = new(paths.Value.ServerLogFile);
            KuroeSessionStartup startup = assemble(paths.Value, logFile);
            if (startup is KuroeSessionStartup.Rejected rejected)
            {
                output.Hint(rejected.Warnings);
                output.Report(rejected.Errors);

                return ExitCodes.Failure;
            }

            KuroeSessionStartup.Started started = (KuroeSessionStartup.Started)startup;
            output.Hint(started.Warnings);

            await using (started.Session.ConfigureAwait(false))
            {
                TaskLoadReport report = started.Session.Restore();
                Error[] recoveryFailures = [.. report.Failures.SelectMany(failure => failure.Errors)];
                foreach (TaskLoadFailure failure in report.Failures)
                {
                    output.Report(failure.Errors);
                }

                return await serve(
                    started.Session,
                    url,
                    started.Warnings,
                    recoveryFailures,
                    logFile).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            output.Report([Error.Unexpected(ServerErrorCodes.Internal, ex.Message)]);

            return ExitCodes.Failure;
        }
    }
}
