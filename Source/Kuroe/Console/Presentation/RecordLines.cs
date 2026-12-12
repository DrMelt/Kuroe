using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>过程记录的内容构建：按发生顺序呈现全部条目，每条按级别着色。只给行。</summary>
internal static class RecordLines
{
    /// <summary>任务页与执行详情共用的过程记录行。</summary>
    /// <param name="entries">过程记录，按发生顺序。</param>
    /// <param name="withExecution">是否在行首给出条目所属执行。</param>
    public static IReadOnlyList<PageLine> Of(
        IReadOnlyList<ProcessRecordEntry> entries,
        bool withExecution = false)
    {
        List<PageLine> lines = [];
        if (entries.Count == 0)
        {
            lines.Add(PageLine.Hint("还没有记录。"));

            return lines;
        }

        foreach (ProcessRecordEntry entry in entries)
        {
            lines.AddRange(Of(entry, withExecution));
        }

        return lines;
    }

    /// <summary>一条记录：首行是时间、执行、标签与摘要，其余行作为详情缩进。
    /// 一般记录的详情取提示色，警告与错误的详情沿用级别色。</summary>
    private static IEnumerable<PageLine> Of(ProcessRecordEntry entry, bool withExecution)
    {
        Tone tone = ToneTable.Of(entry.Level);
        Tone detailTone = entry.Level == ProcessRecordLevel.Information ? Tone.Hint : tone;
        string execution = withExecution && entry.Execution is { } id ? $" · {id}" : string.Empty;
        string[] text = RecordText.Lines(entry.Text);
        yield return new PageLine($"  {Labels.Clock(entry.At)}{execution} · {entry.Label} · {text[0]}", tone);

        foreach (string line in text.Skip(1))
        {
            yield return new PageLine($"    {line}", detailTone);
        }
    }
}