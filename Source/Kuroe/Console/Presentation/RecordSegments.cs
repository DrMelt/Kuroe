using ErrorOr;
using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>过程记录的内容构建：按记录格式取展示提供者，未登记格式回退文本，解码失败给出错误段并保留文本。
/// 已登记格式的表现段与条目原文并列，原文承载时间、执行与级别。</summary>
internal static class RecordSegments
{
    /// <summary>把过程记录转成页面段。段标题只落在第一段。</summary>
    /// <param name="entries">过程记录，按发生顺序。</param>
    /// <param name="presentations">过程记录展示目录。</param>
    /// <param name="withExecution">是否在行首给出条目所属执行。</param>
    /// <param name="title">首段标题，没有时为空。</param>
    public static IReadOnlyList<PageSegment> Of(
        IReadOnlyList<ProcessRecordEntry> entries,
        ProcessRecordPresentationCatalog presentations,
        bool withExecution = false,
        string? title = null,
        string emptyHint = "还没有记录。")
    {
        if (entries.Count == 0)
        {
            return
            [
                new PageSegment.Text([PageLine.Hint(emptyHint)])
                {
                    Title = title,
                },
            ];
        }

        List<PageSegment> segments = [];
        foreach (ProcessRecordEntry entry in entries)
        {
            if (presentations.Handles(entry.Format))
            {
                ErrorOr<FlowPresentationSection> section = presentations.Section(entry);
                if (section.IsError)
                {
                    segments.Add(new PageSegment.Text(
                        [.. section.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))])
                    {
                        Title = entry.Label,
                    });
                }
                else
                {
                    segments.AddRange(PageSegments.Of(section.Value));
                }
            }

            segments.Add(new PageSegment.Text(RecordLines.Of([entry], withExecution)));
        }

        if (title is { Length: > 0 } && segments.Count > 0)
        {
            segments[0] = segments[0] with { Title = title };
        }

        return segments;
    }
}
