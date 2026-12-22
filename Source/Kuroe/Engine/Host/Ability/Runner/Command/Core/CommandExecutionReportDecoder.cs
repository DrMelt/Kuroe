using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Command;

/// <summary>命令执行的报告解码器：按快照上的执行器身份把命令执行报告解码为中性数据。</summary>
public sealed class CommandExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => CommandExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<CommandExecutionReportPayload> payload = ExecutionReportRead.Read(
            snapshot.Report,
            Executor,
            CommandExecutionReportJson.Default.CommandExecutionReportPayload,
            CommandExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        CommandExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "command",
            report.Phase,
            [
                new ExecutionReportField("program", new ExecutionReportValue.Text(report.Program)),
                new ExecutionReportField("arguments", new ExecutionReportValue.Texts(report.Arguments)),
                new ExecutionReportField("workingDirectory", new ExecutionReportValue.Text(report.WorkingDirectory)),
                new ExecutionReportField("timeoutSeconds", new ExecutionReportValue.Count(report.TimeoutSeconds)),
                new ExecutionReportField("timedOut", new ExecutionReportValue.Flag(report.TimedOut)),
                new ExecutionReportField("exitCode", new ExecutionReportValue.Count(report.ExitCode)),
                new ExecutionReportField("elapsed", new ExecutionReportValue.Elapsed(report.Elapsed)),
                new ExecutionReportField("outputChars", new ExecutionReportValue.Count(report.OutputChars)),
                new ExecutionReportField("truncated", new ExecutionReportValue.Flag(report.Truncated)),
            ],
            report.Detail);
    }
}
