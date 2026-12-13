using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Usage;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Executions;

/// <summary>Llm 执行表现提供者：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class LlmExecutionPresentationProviderTests
{
    private static readonly LlmExecutionPresentationProvider Provider = new();

    [Fact(DisplayName = "提供者认领 Llm 执行器身份")]
    public void The_provider_owns_the_llm_executor_identity() =>
        Assert.Equal(LlmExecutionReports.Executor, Provider.Executor);

    [Fact(DisplayName = "按报告与用量解出各字段")]
    public void The_section_carries_the_report_and_usage_fields()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Failed,
            "fake",
            Tools: 3,
            HasSystemPrompt: true,
            Requests: 2,
            InputTokens: 30,
            OutputTokens: 8,
            ContextTokens: 12,
            ContractPorts: ["结论", "问题"],
            OutstandingPorts: ["问题"],
            Resumable: true,
            Detail: "模型调用失败。");
        ExecutionUsage usage = new(2, 1, new TokenUsage(30, 8, 38, null, null))
        {
            ContextTokens = 12,
        };

        FlowPresentationSection section = Section(payload, usage);

        Assert.Equal("LLM 执行信息", section.Title);
        Assert.Equal(FlowInputPresentation.Messages, section.InputPresentation);
        Assert.Equal("失败", Field(section, "阶段"));
        Assert.Equal("fake", Field(section, "模型"));
        Assert.Equal("3", Field(section, "工具"));
        Assert.Equal("是", Field(section, "系统指令"));
        Assert.Equal(InfoLabels.Requests(usage), Field(section, "请求次数"));
        foreach ((string label, string value) in InfoLabels.TokenEntries(usage))
        {
            Assert.Equal(value, Field(section, label));
        }

        Assert.Equal(InfoLabels.Context(usage), Field(section, "上下文"));
        Assert.Equal("是", Field(section, "恢复数据"));

        FlowSectionElement.Text detail = Assert.IsType<FlowSectionElement.Text>(section.Elements[^1]);
        Assert.Equal(["模型调用失败。"], detail.Lines);
        Assert.Equal(FlowTone.Error, detail.Tone);
    }

    [Fact(DisplayName = "没有失败说明时只留字段")]
    public void An_empty_report_keeps_the_fields_alone()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Started,
            Model: null,
            Tools: 0,
            HasSystemPrompt: false,
            Requests: 0,
            InputTokens: null,
            OutputTokens: null,
            ContextTokens: null,
            ContractPorts: [],
            OutstandingPorts: [],
            Resumable: false,
            Detail: null);

        FlowPresentationSection section = Section(payload);

        Assert.Equal("开始", Field(section, "阶段"));
        Assert.Equal("—", Field(section, "模型"));
        Assert.Equal(InfoLabels.Requests(ExecutionUsage.None), Field(section, "请求次数"));
        Assert.Equal("未提供", Field(section, "用量"));
        Assert.Equal("未提供", Field(section, "上下文"));
        Assert.DoesNotContain(section.Elements, element => element is FlowSectionElement.Text);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void An_unrecorded_report_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(LlmExecutionReports.Executor, ExecutionReport.NotRecorded(LlmExecutionReports.Executor)));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void Another_executor_report_format_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionReport(LlmExecutionReports.Executor, "other.execution.report.v1", "{}")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void An_unreadable_payload_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionReport(LlmExecutionReports.Executor, LlmExecutionReports.Format, "不是 JSON")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "空负载按格式错误报出")]
    public void An_empty_payload_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionReport(LlmExecutionReports.Executor, LlmExecutionReports.Format, "null")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    private static FlowPresentationSection Section(
        LlmExecutionReportPayload payload,
        ExecutionUsage? usage = null)
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                LlmExecutionReportCodec.Encode(payload),
                usage));

        Assert.False(section.IsError, section.FirstError.Description);

        return section.Value;
    }

    private static string Field(FlowPresentationSection section, string name) =>
        FieldOrNull(section, name) ?? throw new InvalidOperationException($"表现段没有字段 {name}。");

    private static string? FieldOrNull(FlowPresentationSection section, string name) =>
        section.Elements
            .OfType<FlowSectionElement.Field>()
            .FirstOrDefault(field => field.Name == name)
            ?.Value;
}