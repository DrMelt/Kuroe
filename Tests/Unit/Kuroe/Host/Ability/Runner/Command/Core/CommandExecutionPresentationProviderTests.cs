using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Command.Tests;

/// <summary>命令执行表现提供者：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class CommandExecutionPresentationProviderTests
{
    private static readonly CommandExecutionPresentationProvider Provider = new();

    [Fact(DisplayName = "提供者认领命令执行器身份")]
    public void The_provider_owns_the_command_executor_identity() =>
        Assert.Equal(CommandExecutionReports.Executor, Provider.Executor);

    [Fact(DisplayName = "按报告解出各字段")]
    public void The_section_carries_the_report_fields()
    {
        CommandExecutionReportPayload payload = new(
            ExecutionReportPhase.Succeeded,
            "dotnet",
            ["--version"],
            @"D:\work",
            TimeoutSeconds: 5,
            TimedOut: false,
            ExitCode: 0,
            Elapsed: TimeSpan.FromSeconds(2),
            OutputChars: 12,
            Detail: null);

        FlowPresentationSection section = Section(payload);

        Assert.Equal("命令执行", section.Title);
        Assert.Equal("成功", Field(section, "阶段"));
        Assert.Equal("dotnet", Field(section, "程序"));
        Assert.Equal("--version", Field(section, "参数"));
        Assert.Equal(@"D:\work", Field(section, "工作目录"));
        Assert.Equal("5 秒", Field(section, "等待上限"));
        Assert.Equal("否", Field(section, "超时"));
        Assert.Equal("0", Field(section, "退出码"));
        Assert.Equal("2秒", Field(section, "耗时"));
        Assert.Equal("12", Field(section, "输出字符"));
        Assert.DoesNotContain(section.Elements, element => element is FlowSectionElement.Text);
    }

    [Fact(DisplayName = "失败报告带出文本形式的说明")]
    public void A_failure_report_carries_the_detail_as_text()
    {
        CommandExecutionReportPayload payload = new(
            ExecutionReportPhase.Failed,
            "dotnet",
            [],
            WorkingDirectory: null,
            TimeoutSeconds: 5,
            TimedOut: true,
            ExitCode: null,
            Elapsed: null,
            OutputChars: 0,
            Detail: "命令超时。\n已终止。");

        FlowPresentationSection section = Section(payload);

        Assert.Equal("—", Field(section, "参数"));
        Assert.Equal("—", Field(section, "工作目录"));
        Assert.Equal("—", Field(section, "退出码"));
        Assert.Equal("—", Field(section, "耗时"));

        FlowSectionElement.Text detail = Assert.IsType<FlowSectionElement.Text>(section.Elements[^1]);
        Assert.Equal(["命令超时。", "已终止。"], detail.Lines);
        Assert.Equal(FlowTone.Error, detail.Tone);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void An_unrecorded_report_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                ExecutionReport.NotRecorded(CommandExecutionReports.Executor)));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void Another_executor_report_format_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                new ExecutionReport(CommandExecutionReports.Executor, "other.execution.report.v1", "{}")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void An_unreadable_payload_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                new ExecutionReport(CommandExecutionReports.Executor, CommandExecutionReports.Format, "不是 JSON")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "报告属于其它执行器时按格式错误报出")]
    public void A_report_from_another_executor_is_a_format_error()
    {
        ExecutionReport report = CommandReportCodec.Encode(new CommandExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "dotnet",
            [],
            WorkingDirectory: null,
            TimeoutSeconds: 1,
            TimedOut: false,
            ExitCode: 0,
            Elapsed: null,
            OutputChars: 0,
            Detail: null));

        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                report with { Executor = new ExecutorIdentity("other") }));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    private static FlowPresentationSection Section(CommandExecutionReportPayload payload)
    {
        ErrorOr<FlowPresentationSection> section = Provider.Section(
            ExecutionSnapshots.With(CommandExecutionReports.Executor, CommandReportCodec.Encode(payload)));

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