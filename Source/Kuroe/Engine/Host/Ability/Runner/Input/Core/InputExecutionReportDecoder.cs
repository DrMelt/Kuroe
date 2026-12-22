using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Input;

/// <summary>输入执行的报告解码器：按快照上的执行器身份把输入执行报告解码为中性数据。</summary>
public sealed class InputExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => InputExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<InputExecutionReportPayload> payload = ExecutionReportRead.Read(
            snapshot.Report,
            Executor,
            InputExecutionReportJson.Default.InputExecutionReportPayload,
            InputExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        InputExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "input",
            report.Phase,
            [
                new ExecutionReportField("step", new ExecutionReportValue.Text(report.Step)),
                new ExecutionReportField("question", new ExecutionReportValue.Text(report.Question)),
                new ExecutionReportField("answered", new ExecutionReportValue.Flag(report.Answered)),
                new ExecutionReportField("answerChars", new ExecutionReportValue.Count(report.AnswerChars)),
                new ExecutionReportField("waited", new ExecutionReportValue.Elapsed(report.Waited)),
            ],
            report.Detail);
    }
}
