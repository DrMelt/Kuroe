using ErrorOr;
using Kuroe.Console.Diagnostics;
using Kuroe.Console.Presentation;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Diagnostics;

/// <summary>错误与指引：三处（错误行、操作指引、未生效说明）同出口，指引点名对应页面菜单名。</summary>
public sealed class DiagnosticsReportTests
{
    [Fact(DisplayName = "错误行、指引与未生效说明同出口且依序写出")]
    public void Reject_writes_errors_guidance_and_the_not_applied_note()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Reject([Error.Validation(FlowErrorCodes.TaskNotFound, "任务不存在。")]);

        Assert.Equal(
            [
                ("错误：Task.NotFound：任务不存在。", Tone.Error),
                ($"在「{PageNames.Tasks}」菜单里查看任务号。", Tone.Hint),
                (DiagnosticsReport.NotApplied, Tone.Warning),
            ],
            output.Lines);
    }

    [Fact(DisplayName = "指引指向的页面菜单名取自同一常量表")]
    public void Guidance_names_the_page_menu()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Guide(
        [
            Error.Validation(FlowErrorCodes.FlowNotFound, "流程不存在。"),
            Error.Validation(ErrorCodes.ToolFormat, "工具文件不符。"),
        ]);

        Assert.Contains(PageNames.Flows, output.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains(PageNames.Tools, output.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "没有对应指引时不多输出")]
    public void Unknown_code_has_no_guidance()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Guide([Error.Validation("没有这个码", "说明。")]);

        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "动作失败只写错误行与指引，不写未生效说明与成功结果")]
    public void Failure_writes_the_error_and_the_guidance_only()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Failed([Error.Conflict(FlowErrorCodes.TaskTerminated, "任务已终止。")]);

        Assert.Equal(
            [
                ("错误：Task.Terminated：任务已终止。", Tone.Error),
                ($"任务已终止，在「{PageNames.Tasks}」菜单里另提交一个任务。", Tone.Hint),
            ],
            output.Lines);
        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
    }

    [Fact(DisplayName = "多个错误逐条写出，每条各自配指引")]
    public void Every_error_gets_its_own_line_and_guidance()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Failed(
        [
            Error.Validation(FlowErrorCodes.TaskNotFound, "任务不存在。"),
            Error.Validation(FlowErrorCodes.FlowNotFound, "流程不存在。"),
        ]);

        // 错误行先行，随后按同一顺序给出各自的指引
        Assert.Equal(4, output.Lines.Count);
        Assert.All(output.Lines.Take(2), line => Assert.Equal(Tone.Error, line.Tone));
        Assert.All(output.Lines.Skip(2), line => Assert.Equal(Tone.Hint, line.Tone));
        Assert.Contains(PageNames.Tasks, output.Lines[2].Text, StringComparison.Ordinal);
        Assert.Contains(PageNames.Flows, output.Lines[3].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "启动提示逐条按次要信息写出，不带错误行与指引")]
    public void Startup_hints_are_written_as_notes()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Hints([Error.Failure("Flow.Assembly", "流程装配失败。")]);

        Assert.Equal([("流程装配失败。", Tone.Hint)], output.Lines);
    }

    [Fact(DisplayName = "警告与次要信息各按自己的色调写出")]
    public void Warnings_and_notes_use_their_own_tones()
    {
        RecordingOutput output = new();
        DiagnosticsReport diagnostics = new(output);

        diagnostics.Warn(AssistantLines.BusyRefused);
        diagnostics.Note("固定=写死的值");

        Assert.Equal(
            [(AssistantLines.BusyRefused, Tone.Warning), ("固定=写死的值", Tone.Hint)],
            output.Lines);
    }
}