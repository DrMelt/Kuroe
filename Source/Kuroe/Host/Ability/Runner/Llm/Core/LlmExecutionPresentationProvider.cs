using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行的表现提供者：按快照上的执行器身份把 Llm 执行报告与执行用量解码为表现段。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空表现。</summary>
public sealed class LlmExecutionPresentationProvider : IExecutionPresentationProvider
{
    private const string Title = "LLM 执行信息";

    /// <inheritdoc/>
    public ExecutorIdentity Executor => LlmExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot)
    {
        ErrorOr<LlmExecutionReportPayload> payload = ExecutionReportPayload.Read(
            snapshot.Report,
            Executor,
            LlmExecutionReportJson.Default.LlmExecutionReportPayload,
            LlmExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        LlmExecutionReportPayload report = payload.Value;
        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Field("阶段", ExecutionReportLabels.Phase(report.Phase)),
            new FlowSectionElement.Field("模型", ExecutionReportLabels.Text(report.Model)),
            new FlowSectionElement.Field("工具", ExecutionReportLabels.Count(report.Tools)),
            new FlowSectionElement.Field("系统指令", ExecutionReportLabels.Flag(report.HasSystemPrompt)),
            new FlowSectionElement.Field("请求次数", InfoLabels.Requests(snapshot.Usage)),
            .. InfoLabels.TokenEntries(snapshot.Usage)
                .Select(entry => new FlowSectionElement.Field(entry.Label, entry.Value)),
            new FlowSectionElement.Field("上下文", InfoLabels.Context(snapshot.Usage)),
            new FlowSectionElement.Field("恢复数据", ExecutionReportLabels.Flag(report.Resumable)),
            .. Detail(report.Detail),
        ];

        return new FlowPresentationSection(Title, elements)
        {
            InputPresentation = FlowInputPresentation.Messages,
        };
    }

    private static IEnumerable<FlowSectionElement> Detail(string? detail) =>
        ExecutionReportLabels.Detail(detail) is { } element ? [element] : [];
}