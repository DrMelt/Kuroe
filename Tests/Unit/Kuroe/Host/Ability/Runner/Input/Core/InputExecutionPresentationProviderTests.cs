using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Input.Tests;

/// <summary>输入执行表现提供者：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class InputExecutionPresentationProviderTests
{
    private static readonly InputExecutionPresentationProvider Provider = new();

    [Fact(DisplayName = "提供者认领输入执行器身份")]
    public void The_provider_owns_the_input_executor_identity() =>
        Assert.Equal(InputExecutionReports.Executor, Provider.Executor);

    [Fact(DisplayName = "按报告解出各字段")]
    public void The_section_carries_the_report_fields()
    {
        FlowPresentationSection section = Section(new InputExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "收话",
            "要做什么",
            Answered: true,
            AnswerChars: 7,
            Waited: TimeSpan.FromSeconds(3),
            Detail: null));

        Assert.Equal("输入等待", section.Title);
        Assert.Equal("成功", Field(section, "阶段"));
        Assert.Equal("收话", Field(section, "步骤"));
        Assert.Equal("要做什么", Field(section, "提问"));
        Assert.Equal("是", Field(section, "已收到回答"));
        Assert.Equal("7", Field(section, "回答字符"));
        Assert.Equal("3秒", Field(section, "等待耗时"));
        Assert.DoesNotContain(section.Elements, element => element is FlowSectionElement.Text);
    }

    [Fact(DisplayName = "失败报告带出文本形式的说明")]
    public void A_failure_report_carries_the_detail_as_text()
    {
        FlowPresentationSection section = Section(new InputExecutionReportPayload(
            ExecutionReportPhase.Failed,
            "收话",
            Question: null,
            Answered: false,
            AnswerChars: 0,
            Waited: null,
            Detail: "等待被取消。"));

        Assert.Equal("—", Field(section, "提问"));
        Assert.Equal("—", Field(section, "等待耗时"));

        FlowSectionElement.Text detail = Assert.IsType<FlowSectionElement.Text>(section.Elements[^1]);
        Assert.Equal(["等待被取消。"], detail.Lines);
        Assert.Equal(FlowTone.Error, detail.Tone);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void An_unrecorded_report_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                InputExecutionReports.Executor,
                ExecutionReport.NotRecorded(InputExecutionReports.Executor)));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void Another_executor_report_format_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                InputExecutionReports.Executor,
                new ExecutionReport(InputExecutionReports.Executor, "other.execution.report.v1", "{}")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void An_unreadable_payload_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                InputExecutionReports.Executor,
                new ExecutionReport(InputExecutionReports.Executor, InputExecutionReports.Format, "不是 JSON")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    private static FlowPresentationSection Section(InputExecutionReportPayload payload)
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(InputExecutionReports.Executor, InputReportCodec.Encode(payload)));

        Assert.False(section.IsError, section.FirstError.Description);

        return section.Value;
    }

    private static string Field(FlowPresentationSection section, string name) =>
        section.Elements
            .OfType<FlowSectionElement.Field>()
            .FirstOrDefault(field => field.Name == name)
            ?.Value
        ?? throw new InvalidOperationException($"表现段没有字段 {name}。");
}