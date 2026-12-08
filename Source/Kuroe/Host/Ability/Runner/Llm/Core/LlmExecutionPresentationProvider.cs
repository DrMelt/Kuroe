using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行的表现提供者：按快照上的执行器身份把 Llm 执行报告解码为表现段。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空表现。</summary>
public sealed class LlmExecutionPresentationProvider : IExecutionPresentationProvider
{
    private const string Title = "Llm 执行";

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
            new FlowSectionElement.Field("请求次数", ExecutionReportLabels.Count(report.Requests)),
            new FlowSectionElement.Field("输入 token", ExecutionReportLabels.Count(report.InputTokens)),
            new FlowSectionElement.Field("输出 token", ExecutionReportLabels.Count(report.OutputTokens)),
            new FlowSectionElement.Field("上下文 token", ExecutionReportLabels.Count(report.ContextTokens)),
            new FlowSectionElement.Field("恢复数据", ExecutionReportLabels.Flag(report.Resumable)),
            .. Ports("契约端口", report.ContractPorts),
            .. Ports("未交回端口", report.OutstandingPorts),
            .. Detail(report.Detail),
        ];

        return new FlowPresentationSection(Title, elements);
    }

    private static IEnumerable<FlowSectionElement> Ports(string label, IReadOnlyList<string> ports) =>
        ports.Count == 0 ? [] : [new FlowSectionElement.Field(label, string.Join('、', ports))];

    private static IEnumerable<FlowSectionElement> Detail(string? detail) =>
        ExecutionReportLabels.Detail(detail) is { } element ? [element] : [];
}