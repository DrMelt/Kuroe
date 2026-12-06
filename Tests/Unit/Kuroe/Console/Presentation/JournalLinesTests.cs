using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Journal;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>过程记录的行：按发生顺序呈现全部条目，不按条数截断；存档恢复的丢弃条数照常提示。</summary>
public sealed class JournalLinesTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "过程记录超过四十条时首条与末条都呈现")]
    public void All_entries_are_presented_without_a_count_limit()
    {
        IReadOnlyList<JournalEntry> entries =
        [
            .. Enumerable.Range(0, 50)
                .Select(index => new JournalEntry(At.AddSeconds(index), JournalLevel.Information, "信息", $"条目 {index}")),
        ];

        IReadOnlyList<ContentLine> lines = JournalLines.Of(entries);

        Assert.Equal(50, lines.Count);
        Assert.Contains(lines, line => line.Text.Contains("条目 0", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.Contains("条目 49", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Text.Contains("只呈现最近", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "存档恢复的丢弃条数照常提示")]
    public void Dropped_entries_are_still_reported()
    {
        IReadOnlyList<ContentLine> lines = JournalLines.Of(
            [new JournalEntry(At, JournalLevel.Information, "信息", "一条")],
            dropped: 3);

        Assert.Equal("更早的 3 条记录已丢弃。", lines[0].Text);
        Assert.Equal(Tone.Hint, lines[0].Tone);
        Assert.Contains(lines, line => line.Text.Contains("一条", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "一般记录的详情取提示色，摘要保持正文色")]
    public void Detail_lines_are_secondary()
    {
        IReadOnlyList<ContentLine> lines = JournalLines.Of(
            [new JournalEntry(At, JournalLevel.Information, "信息", "摘要\n详情")]);

        Assert.Equal(Tone.Normal, lines[0].Tone);
        Assert.Equal(Tone.Hint, lines[1].Tone);
    }

    [Fact(DisplayName = "没有记录时给一行提示")]
    public void Empty_journal_states_it()
    {
        ContentLine line = Assert.Single(JournalLines.Of([]));

        Assert.Equal("还没有记录。", line.Text);
        Assert.Equal(Tone.Hint, line.Tone);
    }
}