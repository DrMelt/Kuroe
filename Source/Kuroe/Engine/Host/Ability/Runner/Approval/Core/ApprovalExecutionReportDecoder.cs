using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Approval;

/// <summary>审批执行的报告解码器：按快照上的执行器身份把审批执行报告解码为中性数据。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空数据。</summary>
public sealed class ApprovalExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => ApprovalExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<ApprovalExecutionReportPayload> payload = ExecutionReportRead.Read(
            snapshot.Report,
            Executor,
            ApprovalExecutionReportJson.Default.ApprovalExecutionReportPayload,
            ApprovalExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        ApprovalExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "approval",
            report.Phase,
            [
                new ExecutionReportField("step", new ExecutionReportValue.Text(report.Step)),
                new ExecutionReportField("question", new ExecutionReportValue.Text(report.Question)),
                new ExecutionReportField("approved", new ExecutionReportValue.Flag(report.Approved)),
                new ExecutionReportField("outputPorts", new ExecutionReportValue.Count(report.OutputPorts)),
                new ExecutionReportField("waited", new ExecutionReportValue.Elapsed(report.Waited)),
            ],
            report.Detail);
    }
}
