using ErrorOr;
using Kuroe.ConsoleTui.Diagnostics;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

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
}