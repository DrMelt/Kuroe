using Kuroe.Console.Ports;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>表现段的 ViewModel 工厂：把中性表现段按元素类型换成页面段，字段与文本相邻同类元素各自合成一段，
/// 表格与树各成一段；段标题落在该段的第一个结果上。元素色调换成语义色调，界面库类型不进入这里。</summary>
internal static class PageSegments
{
    /// <summary>一个表现段换成的页面段，按元素给出顺序。</summary>
    /// <param name="section">表现段。</param>
    public static IReadOnlyList<PageSegment> Of(FlowPresentationSection section)
    {
        List<PageSegment> segments = [];
        List<PageField> fields = [];
        List<PageLine> lines = [];

        void FlushFields()
        {
            if (fields.Count > 0)
            {
                segments.Add(new PageSegment.Fields([.. fields]));
                fields.Clear();
            }
        }

        void FlushLines()
        {
            if (lines.Count > 0)
            {
                segments.Add(new PageSegment.Text([.. lines]));
                lines.Clear();
            }
        }

        foreach (FlowSectionElement element in section.Elements)
        {
            switch (element)
            {
                case FlowSectionElement.Field field:
                    FlushLines();
                    fields.Add(new PageField(field.Name, field.Value, ToneOf(element.Tone)));

                    break;

                case FlowSectionElement.Text text:
                    FlushFields();
                    lines.AddRange(text.Lines.Select(line => new PageLine(line, ToneOf(element.Tone))));

                    break;

                case FlowSectionElement.Table table:
                    FlushFields();
                    FlushLines();
                    segments.Add(new PageSegment.Table(new PageTable(
                        table.Headers,
                        [
                            .. table.Rows.Select(row => new PageTableRow(
                                row,
                                Tone: element.Tone == FlowTone.Normal ? null : ToneOf(element.Tone))),
                        ]))
                    {
                        ScrollsWithRegion = true,
                    });

                    break;

                case FlowSectionElement.Tree tree:
                    FlushFields();
                    FlushLines();
                    segments.Add(new PageSegment.Tree(new PageTree(
                        [.. tree.Nodes.Select(node => NodeOf(node))])));

                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(section), element.GetType().Name);
            }
        }

        FlushFields();
        FlushLines();

        if (segments.Count == 0)
        {
            return [];
        }

        IReadOnlyList<PageSegment> titled = section.Title is { Length: > 0 } title
            ? [segments[0] with { Title = title }, .. segments.Skip(1)]
            : segments;

        return titled;
    }

    /// <summary>多个表现段换成的页面段，按段序连接，空段不出现。</summary>
    /// <param name="sections">表现段。</param>
    public static IReadOnlyList<PageSegment> Of(IReadOnlyList<FlowPresentationSection> sections) =>
        [.. sections.SelectMany(Of)];

    /// <summary>表现元素的语义色调换成页面色调。</summary>
    /// <param name="tone">表现元素的色调。</param>
    public static Tone ToneOf(FlowTone tone) => tone switch
    {
        FlowTone.Hint => Tone.Hint,
        FlowTone.Warning => Tone.Warning,
        FlowTone.Error => Tone.Error,
        FlowTone.Success => Tone.Success,
        _ => Tone.Normal,
    };

    /// <summary>表现段的树节点换成页面树的节点，子节点按给出顺序。</summary>
    /// <param name="node">表现段节点。</param>
    private static PageTreeNode NodeOf(FlowSectionNode node) =>
        new(node.Label, [.. node.Children.Select(child => NodeOf(child))], Tone: ToneOf(node.Tone));
}