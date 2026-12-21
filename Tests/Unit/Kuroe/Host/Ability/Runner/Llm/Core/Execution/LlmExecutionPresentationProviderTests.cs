using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Execution;

/// <summary>Llm 执行表现提供者：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class LlmExecutionPresentationProviderTests
{
    private static readonly LlmExecutionPresentationProvider Provider = new();

    [Fact(DisplayName = "提供者认领 Llm 执行器身份")]
    public void TheProviderOwnsTheLlmExecutorIdentity() =>
        Assert.Equal(LlmExecutionReports.Executor, Provider.Executor);

    [Fact(DisplayName = "按报告与用量解出各字段")]
    public void TheSectionCarriesTheReportAndUsageFields()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Failed,
            "fake",
            Tools: 3,
            HasSystemPrompt: true,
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
        Assert.Equal(LlmUsageLabels.Requests(usage), Field(section, "请求次数"));
        foreach ((string label, string value) in LlmUsageLabels.TokenEntries(usage))
        {
            Assert.Equal(value, Field(section, label));
        }

        Assert.Equal(LlmUsageLabels.Context(usage), Field(section, "上下文"));
        Assert.Equal("是", Field(section, "恢复数据"));

        FlowSectionElement.Text detail = Assert.IsType<FlowSectionElement.Text>(section.Elements[^1]);
        Assert.Equal(["模型调用失败。"], detail.Lines);
        Assert.Equal(FlowTone.Error, detail.Tone);
    }

    [Fact(DisplayName = "没有失败说明时只留字段")]
    public void AnEmptyReportKeepsTheFieldsAlone()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Started,
            Model: null,
            Tools: 0,
            HasSystemPrompt: false,
            ContractPorts: [],
            OutstandingPorts: [],
            Resumable: false,
            Detail: null);

        FlowPresentationSection section = Section(payload);

        Assert.Equal("开始", Field(section, "阶段"));
        Assert.Equal("—", Field(section, "模型"));
        Assert.Equal(LlmUsageLabels.Requests(ExecutionUsage.None), Field(section, "请求次数"));
        Assert.Equal("未提供", Field(section, "用量"));
        Assert.Equal("未提供", Field(section, "上下文"));
        Assert.DoesNotContain(section.Elements, element => element is FlowSectionElement.Text);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void AnUnrecordedReportIsAFormatError()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(LlmExecutionReports.Executor));

        section.AssertErrorCode(PresentationErrorCodes.Report);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void AnotherExecutorReportFormatIsAFormatError()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionData(
                    Custom: LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                    Report: new ExecutionPayload("other.execution.report.v1", "{}"))));

        section.AssertErrorCode(PresentationErrorCodes.Report);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionData(
                    Custom: LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                    Report: new ExecutionPayload(LlmExecutionReports.Format, "不是 JSON"))));

        section.AssertErrorCode(PresentationErrorCodes.Report);
    }

    [Fact(DisplayName = "空负载按格式错误报出")]
    public void AnEmptyPayloadIsAFormatError()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionData(
                    Custom: LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                    Report: new ExecutionPayload(LlmExecutionReports.Format, "null"))));

        section.AssertErrorCode(PresentationErrorCodes.Report);
    }

    [Fact(DisplayName = "缺少自定义数据按数据错误报出")]
    public void AMissingCustomDataIsADataError()
    {
        ExecutionSnapshot snapshot = ExecutionSnapshots.With(
            LlmExecutionReports.Executor,
            new ExecutionData(Report: LlmExecutionReportCodec.Encode(ReportPayload())));

        ErrorOr<FlowPresentationSection> section = Provider.Section(snapshot);
        ErrorOr<FlowPresentationSection?> summary = Provider.Summary(snapshot);

        section.AssertErrorCode(PresentationErrorCodes.Data);
        summary.AssertErrorCode(PresentationErrorCodes.Data);
    }

    [Fact(DisplayName = "自定义数据负载不可读按数据错误报出")]
    public void AnUnreadableCustomDataPayloadIsADataError()
    {
        ExecutionSnapshot snapshot = ExecutionSnapshots.With(
            LlmExecutionReports.Executor,
            new ExecutionData(
                Custom: new ExecutionPayload(LlmExecutionData.Format, "不是 JSON"),
                Report: LlmExecutionReportCodec.Encode(ReportPayload())));

        ErrorOr<FlowPresentationSection> section = Provider.Section(snapshot);
        ErrorOr<FlowPresentationSection?> summary = Provider.Summary(snapshot);

        section.AssertErrorCode(PresentationErrorCodes.Data);
        summary.AssertErrorCode(PresentationErrorCodes.Data);
    }

    [Fact(DisplayName = "摘要带出请求次数、上下文与 token")]
    public void TheSummaryCarriesRequestsContextAndTokens()
    {
        ExecutionUsage usage = new(2, 1, new TokenUsage(30, 8, 38, 4, 2))
        {
            ContextTokens = 12,
        };
        ExecutionSnapshot snapshot = ExecutionSnapshots.With(
            LlmExecutionReports.Executor,
            new ExecutionData(
                Custom: LlmExecutionDataCodec.Encode(usage),
                Report: LlmExecutionReportCodec.Encode(ReportPayload())));

        ErrorOr<FlowPresentationSection?> summary = Provider.Summary(snapshot);

        Assert.False(summary.IsError, summary.FirstError.Description);
        FlowPresentationSection section = summary.Value
            ?? throw new InvalidOperationException("没有摘要。");
        Assert.Equal("用量", section.Title);
        Assert.Equal(LlmUsageLabels.Requests(usage), Field(section, "请求次数"));
        Assert.Equal(LlmUsageLabels.Context(usage), Field(section, "上下文"));
        foreach ((string label, string value) in LlmUsageLabels.TokenEntries(usage))
        {
            Assert.Equal(value, Field(section, label));
        }
    }

    [Fact(DisplayName = "没有模型请求的执行没有摘要")]
    public void AnExecutionWithoutModelRequestsHasNoSummary()
    {
        ExecutionSnapshot snapshot = ExecutionSnapshots.With(
            LlmExecutionReports.Executor,
            new ExecutionData(
                Custom: LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                Report: LlmExecutionReportCodec.Encode(ReportPayload())));

        ErrorOr<FlowPresentationSection?> summary = Provider.Summary(snapshot);

        Assert.False(summary.IsError, summary.FirstError.Description);
        Assert.Null(summary.Value);
    }

    private static LlmExecutionReportPayload ReportPayload() => new(
        ExecutionReportPhase.Started,
        Model: null,
        Tools: 0,
        HasSystemPrompt: false,
        ContractPorts: [],
        OutstandingPorts: [],
        Resumable: false,
        Detail: null);

    private static FlowPresentationSection Section(
        LlmExecutionReportPayload payload,
        ExecutionUsage? usage = null)
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionData(
                    Custom: LlmExecutionDataCodec.Encode(usage ?? ExecutionUsage.None),
                    Report: LlmExecutionReportCodec.Encode(payload))));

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