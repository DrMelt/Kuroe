using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Records;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>过程记录的行：按发生顺序呈现全部条目，不按条数截断。</summary>
public sealed class RecordLinesTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "过程记录超过四十条时首条与末条都呈现")]
    public void All_entries_are_presented_without_a_count_limit()
    {
        IReadOnlyList<ProcessRecordEntry> entries =
        [
            .. Enumerable.Range(0, 50)
                .Select(index => new ProcessRecordEntry(At.AddSeconds(index), ProcessRecordLevel.Information, "信息", $"条目 {index}")),
        ];

        IReadOnlyList<PageLine> lines = RecordLines.Of(entries);

        Assert.Equal(50, lines.Count);
        Assert.Contains(lines, line => line.Text.Contains("条目 0", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.Contains("条目 49", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Text.Contains("只呈现最近", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "一般记录的详情取提示色，摘要保持正文色")]
    public void Detail_lines_are_secondary()
    {
        IReadOnlyList<PageLine> lines = RecordLines.Of(
            [new ProcessRecordEntry(At, ProcessRecordLevel.Information, "信息", "摘要\n详情")]);

        Assert.Equal(Tone.Normal, lines[0].Tone);
        Assert.Equal(Tone.Hint, lines[1].Tone);
    }

    [Fact(DisplayName = "任务记录页给执行条目带上执行号")]
    public void Task_records_mark_the_execution()
    {
        IReadOnlyList<PageLine> lines = RecordLines.Of(
            [new ProcessRecordEntry(At, ProcessRecordLevel.Information, "工具", "调用", new ExecutionId(7))],
            withExecution: true);

        Assert.Contains("执行 #7", lines[0].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "没有记录时给一行提示")]
    public void Empty_recordWriter_states_it()
    {
        PageLine line = Assert.Single(RecordLines.Of([]));

        Assert.Equal("还没有记录。", line.Text);
        Assert.Equal(Tone.Hint, line.Tone);
    }
}