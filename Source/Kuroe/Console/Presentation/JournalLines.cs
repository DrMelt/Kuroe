using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>过程记录的内容构建：按发生顺序呈现全部条目，每条按级别着色。只给行。</summary>
internal static class JournalLines
{
    /// <summary>任务页与执行详情共用的过程记录行。</summary>
    /// <param name="entries">过程记录，按发生顺序。</param>
    /// <param name="dropped">已被丢弃的更早记录条数。</param>
    public static IReadOnlyList<PageLine> Of(IReadOnlyList<JournalEntry> entries, int dropped = 0)
    {
        List<PageLine> lines = [];
        if (dropped > 0)
        {
            lines.Add(PageLine.Hint($"更早的 {dropped} 条记录已丢弃。"));
        }

        if (entries.Count == 0)
        {
            lines.Add(PageLine.Hint("还没有记录。"));

            return lines;
        }

        foreach (JournalEntry entry in entries)
        {
            lines.AddRange(Of(entry));
        }

        return lines;
    }

    /// <summary>一条记录：首行是时间、标签与摘要，其余行作为详情缩进。
    /// 一般记录的详情取提示色，警告与错误的详情沿用级别色。</summary>
    private static IEnumerable<PageLine> Of(JournalEntry entry)
    {
        Tone tone = ToneTable.Of(entry.Level);
        Tone detailTone = entry.Level == JournalLevel.Information ? Tone.Hint : tone;
        string[] text = JournalText.Lines(entry.Text);
        yield return new PageLine($"  {Labels.Clock(entry.At)} · {entry.Label} · {text[0]}", tone);

        foreach (string line in text.Skip(1))
        {
            yield return new PageLine($"    {line}", detailTone);
        }
    }
}