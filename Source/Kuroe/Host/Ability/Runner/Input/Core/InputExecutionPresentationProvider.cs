using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Runner.Input;

/// <summary>输入执行的表现提供者：按快照上的执行器身份把输入执行报告解码为表现段。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空表现。</summary>
public sealed class InputExecutionPresentationProvider : IExecutionPresentationProvider
{
    private const string Title = "输入等待";

    /// <inheritdoc/>
    public ExecutorIdentity Executor => InputExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot)
    {
        ErrorOr<InputExecutionReportPayload> payload = ExecutionReportPayload.Read(
            snapshot,
            Executor,
            InputExecutionReportJson.Default.InputExecutionReportPayload,
            InputExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        InputExecutionReportPayload report = payload.Value;
        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Field("阶段", ExecutionReportLabels.Phase(report.Phase)),
            new FlowSectionElement.Field("步骤", report.Step),
            new FlowSectionElement.Field("提问", ExecutionReportLabels.Text(report.Question)),
            new FlowSectionElement.Field("已收到回答", ExecutionReportLabels.Flag(report.Answered)),
            new FlowSectionElement.Field("回答字符", ExecutionReportLabels.Count(report.AnswerChars)),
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