using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行的表现提供者：按快照上的执行器身份把 Llm 执行报告与 Llm 自有用量数据解码为表现段。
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
            snapshot,
            Executor,
            LlmExecutionReportJson.Default.LlmExecutionReportPayload,
            LlmExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        LlmExecutionReportPayload report = payload.Value;
        ErrorOr<ExecutionUsage> usage = Usage(snapshot);
        if (usage.IsError)
        {
            return usage.ErrorsOrEmptyList;
        }

        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Field("阶段", ExecutionReportLabels.Phase(report.Phase)),
            new FlowSectionElement.Field("模型", ExecutionReportLabels.Text(report.Model)),
            new FlowSectionElement.Field("工具", ExecutionReportLabels.Count(report.Tools)),
            new FlowSectionElement.Field("系统指令", ExecutionReportLabels.Flag(report.HasSystemPrompt)),
            .. UsageElements(usage.Value),
            new FlowSectionElement.Field("恢复数据", ExecutionReportLabels.Flag(report.Resumable)),
            .. Detail(report.Detail),
        ];

        return new FlowPresentationSection(Title, elements)
        {
            InputPresentation = FlowInputPresentation.Messages,
        };
    }

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot)
    {
        ErrorOr<ExecutionUsage> usage = Usage(snapshot);
        if (usage.IsError)
        {
            return usage.ErrorsOrEmptyList;
        }

        if (usage.Value.RequestCount == 0)
        {
            return (FlowPresentationSection?)null;
        }

        return new FlowPresentationSection(
            "用量",
            [
                new FlowSectionElement.Field("请求次数", LlmUsageLabels.Requests(usage.Value)),
                new FlowSectionElement.Field("上下文", LlmUsageLabels.Context(usage.Value)),
                .. LlmUsageLabels.TokenEntries(usage.Value)
                    .Select(entry => new FlowSectionElement.Field(entry.Label, entry.Value)),
            ]);
    }

    private static ErrorOr<ExecutionUsage> Usage(ExecutionSnapshot snapshot)
    {
        if (snapshot.Data.Custom is not { } data)
        {
            return Error.Failure(
                PresentationErrorCodes.Data,
                "Llm 执行缺少执行数据。");
        }

        try
        {
            return LlmExecutionDataCodec.Decode(data);
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return Error.Failure(PresentationErrorCodes.Data, $"Llm 执行数据无法读取：{exception.Message}");
        }
    }

    private static IEnumerable<FlowSectionElement> UsageElements(ExecutionUsage usage) =>
    [
        new FlowSectionElement.Field("请求次数", LlmUsageLabels.Requests(usage)),
        .. LlmUsageLabels.TokenEntries(usage)
            .Select(entry => new FlowSectionElement.Field(entry.Label, entry.Value)),
        new FlowSectionElement.Field("上下文", LlmUsageLabels.Context(usage)),
    ];

    private static IEnumerable<FlowSectionElement> Detail(string? detail) =>
        ExecutionReportLabels.Detail(detail) is { } element ? [element] : [];
}
