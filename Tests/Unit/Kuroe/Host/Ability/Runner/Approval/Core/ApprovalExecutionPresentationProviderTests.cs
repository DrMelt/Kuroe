using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Approval.Tests;

/// <summary>审批执行表现提供者：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class ApprovalExecutionPresentationProviderTests
{
    private static readonly ApprovalExecutionPresentationProvider Provider = new();

    [Fact(DisplayName = "提供者认领审批执行器身份")]
    public void The_provider_owns_the_approval_executor_identity() =>
        Assert.Equal(ApprovalExecutionReports.Executor, Provider.Executor);

    [Fact(DisplayName = "按报告解出各字段")]
    public void The_section_carries_the_report_fields()
    {
        FlowPresentationSection section = Section(new ApprovalExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "批准",
            "是否合并",
            Approved: true,
            OutputPorts: 2,
            Waited: TimeSpan.FromSeconds(4),
            Detail: null));

        Assert.Equal("审批等待", section.Title);
        Assert.Equal("成功", Field(section, "阶段"));
        Assert.Equal("批准", Field(section, "步骤"));
        Assert.Equal("是否合并", Field(section, "提问"));
        Assert.Equal("是", Field(section, "已批准"));
        Assert.Equal("2", Field(section, "产出端口"));
        Assert.Equal("4秒", Field(section, "等待耗时"));
        Assert.DoesNotContain(section.Elements, element => element is FlowSectionElement.Text);
    }

    [Fact(DisplayName = "失败报告带出文本形式的说明")]
    public void A_failure_report_carries_the_detail_as_text()
    {
        FlowPresentationSection section = Section(new ApprovalExecutionReportPayload(
            ExecutionReportPhase.Interrupted,
            "批准",
            Question: null,
            Approved: false,
            OutputPorts: 0,
            Waited: null,
            Detail: "等待被中断。"));

        Assert.Equal("中断", Field(section, "阶段"));
        Assert.Equal("—", Field(section, "提问"));
        Assert.Equal("否", Field(section, "已批准"));
        Assert.Equal("0", Field(section, "产出端口"));

        FlowSectionElement.Text detail = Assert.IsType<FlowSectionElement.Text>(section.Elements[^1]);
        Assert.Equal(["等待被中断。"], detail.Lines);
        Assert.Equal(FlowTone.Error, detail.Tone);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void An_unrecorded_report_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                ApprovalExecutionReports.Executor,
                ExecutionReport.NotRecorded(ApprovalExecutionReports.Executor)));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void Another_executor_report_format_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                ApprovalExecutionReports.Executor,
                new ExecutionReport(ApprovalExecutionReports.Executor, "other.execution.report.v1", "{}")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void An_unreadable_payload_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                ApprovalExecutionReports.Executor,
                new ExecutionReport(ApprovalExecutionReports.Executor, ApprovalExecutionReports.Format, "不是 JSON")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    private static FlowPresentationSection Section(ApprovalExecutionReportPayload payload)
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(ApprovalExecutionReports.Executor, ApprovalReportCodec.Encode(payload)));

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