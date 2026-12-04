using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>过程记录的内容构建：最多呈现最近若干条，更早的只报条数，每条按级别着色。只给行。</summary>
internal static class JournalLines
{
    /// <summary>最多呈现的记录数，更早的只报条数。</summary>
    public const int Limit = 40;

    /// <summary>任务页与执行详情共用的过程记录行。</summary>
    /// <param name="entries">过程记录，按发生顺序。</param>
    /// <param name="dropped">已被丢弃的更早记录条数。</param>
    public static IReadOnlyList<ContentLine> Of(IReadOnlyList<JournalEntry> entries, int dropped = 0)
    {
        List<ContentLine> lines = [];
        if (dropped > 0)
        {
            lines.Add(new ContentLine($"更早的 {dropped} 条记录已丢弃。", Tone.Hint));
        }

        IReadOnlyList<JournalEntry> shown = [.. entries.Skip(Math.Max(0, entries.Count - Limit))];
        if (entries.Count > shown.Count)
        {
            lines.Add(new ContentLine($"只呈现最近 {shown.Count} 条记录。", Tone.Hint));
        }

        if (shown.Count == 0)
        {
            lines.Add(new ContentLine("还没有记录。", Tone.Hint));

            return lines;
        }

        foreach (JournalEntry entry in shown)
        {
            lines.AddRange(Of(entry));
        }

        return lines;
    }

    /// <summary>一条记录：首行是时间、标签与摘要，其余行作为详情缩进。</summary>
    private static IEnumerable<ContentLine> Of(JournalEntry entry)
    {
        Tone tone = ToneTable.Of(entry.Level);
        string[] text = JournalText.Lines(entry.Text);
        yield return new ContentLine($"  {Labels.Clock(entry.At)} · {entry.Label} · {text[0]}", tone);

        foreach (string line in text.Skip(1))
        {
            yield return new ContentLine($"    {line}", tone);
        }
    }
}