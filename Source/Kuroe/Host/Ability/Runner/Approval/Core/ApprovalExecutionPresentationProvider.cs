using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Runner.Approval;

/// <summary>审批执行的表现提供者：按快照上的执行器身份把审批执行报告解码为表现段。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空表现。</summary>
public sealed class ApprovalExecutionPresentationProvider : IExecutionPresentationProvider
{
    private const string Title = "审批等待";

    /// <inheritdoc/>
    public ExecutorIdentity Executor => ApprovalExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot)
    {
        ErrorOr<ApprovalExecutionReportPayload> payload = ExecutionReportPayload.Read(
            snapshot,
            Executor,
            ApprovalExecutionReportJson.Default.ApprovalExecutionReportPayload,
            ApprovalExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        ApprovalExecutionReportPayload report = payload.Value;
        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Field("阶段", ExecutionReportLabels.Phase(report.Phase)),
            new FlowSectionElement.Field("步骤", report.Step),
            new FlowSectionElement.Field("提问", ExecutionReportLabels.Text(report.Question)),
            new FlowSectionElement.Field("已批准", ExecutionReportLabels.Flag(report.Approved)),
            new FlowSectionElement.Field("产出端口", ExecutionReportLabels.Count(report.OutputPorts)),
            new FlowSectionElement.Field("等待耗时", ExecutionReportLabels.Elapsed(report.Waited)),
            .. Detail(report.Detail),
        ];

        return new FlowPresentationSection(Title, elements);
    }

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot) =>
        (FlowPresentationSection?)null;

    private static IEnumerable<FlowSectionElement> Detail(string? detail) =>
        ExecutionReportLabels.Detail(detail) is { } element ? [element] : [];
}