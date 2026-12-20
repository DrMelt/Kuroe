using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Tests;

/// <summary>测试用的一页读法：按段序把页面段的条目、字段、文案、树节点与时间线项取出，供用例按段断言，
/// 不改断言语义。条目只取自条目段，字段只取自字段段，文案取自文本段、条目与字段自身的文本，
/// 树节点按层展开成一串文本，时间线按项给出头部与完整正文。表单页面的表单另行读取。</summary>
internal static class PageViews
{
    /// <summary>一页的段，对话页面与表单页面取其段序列。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageSegment> Segments(PageDocument document) => Segments(document.Content);

    /// <summary>一页页面内容的段序列，对话页面为空。</summary>
    /// <param name="view">页面内容。</param>
    public static IReadOnlyList<PageSegment> Segments(PageContent view) => view switch
    {
        PageContent.BlockPage block => block.Segments,
        PageContent.FormPage form => form.Segments,
        _ => [],
    };

    /// <summary>一页的条目：条目段的条目本身，按段序。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageEntry> Entries(PageDocument document) => Entries(Segments(document));

    /// <summary>一组段按段序取出的条目。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<PageEntry> Entries(IEnumerable<PageSegment> segments) =>
        [.. segments.OfType<PageSegment.Entries>().SelectMany(segment => segment.Values)];

    /// <summary>一页的字段：字段段的字段，按段序。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageField> Fields(PageDocument document) => Fields(Segments(document));

    /// <summary>一组段按段序取出的字段。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<PageField> Fields(IEnumerable<PageSegment> segments) =>
        [.. segments.OfType<PageSegment.Fields>().SelectMany(segment => segment.Values)];

    /// <summary>一页的文案：文本段的行、条目、字段与树节点的文本，按段序；对话页面取顶部信息行与消息流。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageLine> Texts(PageDocument document) =>
        document.Content is PageContent.ChatPage chat
            ? [.. chat.Chat.Header, .. Texts(chat.Chat)]
            : Texts(Segments(document));

    /// <summary>一组段按段序取出的文案。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<PageLine> Texts(IEnumerable<PageSegment> segments) =>
        [.. segments.SelectMany(TextsOf)];

    /// <summary>对话工作区的消息内容行，按消息与内容段顺序逐行展开；可折叠段按头部、正文展开。</summary>
    /// <param name="chat">对话工作区。</param>
    public static IReadOnlyList<PageLine> Texts(PageChat chat)
    {
        List<PageLine> lines = [];
        foreach (ChatMessage message in chat.Messages)
        {
            foreach (ChatPart part in message.Parts)
            {
                switch (part)
                {
                    case ChatPart.Text text:
                        lines.AddRange(text.Lines);
                        break;
                    case ChatPart.Block block:
                        lines.Add(new PageLine(block.Header, block.HeaderTone));
                        lines.AddRange(BodyLines(block.Body).Select(line => new PageLine(line, block.BodyTone)));
                        break;
                }
            }
        }

        return lines;
    }

    /// <summary>一条消息最后一段文本段的文本行，没有文本段时为空串。</summary>
    /// <param name="message">消息。</param>
    public static PageLine Body(ChatMessage message) =>
        message.Parts.OfType<ChatPart.Text>().LastOrDefault()?.Lines[^1]
        ?? new PageLine(string.Empty, Tone.Normal);

    /// <summary>一条消息的可折叠段，按原顺序。</summary>
    /// <param name="message">消息。</param>
    public static IReadOnlyList<ChatPart.Block> Blocks(ChatMessage message) =>
        [.. message.Parts.OfType<ChatPart.Block>()];

    /// <summary>一页的时间线项，按段序。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageTimelineItem> TimelineItems(PageDocument document) => TimelineItems(Segments(document));

    /// <summary>一组段按段序取出的时间线项。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<PageTimelineItem> TimelineItems(IEnumerable<PageSegment> segments) =>
        [.. segments.OfType<PageSegment.Timeline>().SelectMany(segment => segment.Items)];

    /// <summary>一页的树节点文本，按树的次序逐层展开。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<string> TreeTexts(PageDocument document) => TreeTexts(Segments(document));

    /// <summary>一组段按段序取出的树节点文本。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<string> TreeTexts(IEnumerable<PageSegment> segments) =>
        [.. segments.OfType<PageSegment.Tree>().SelectMany(segment => TreeTexts(segment.Value))];

    /// <summary>一棵树的节点文本，按树的次序逐层展开。</summary>
    /// <param name="tree">树。</param>
    public static IReadOnlyList<string> TreeTexts(PageTree tree) => [.. Flatten(tree.Roots)];

    /// <summary>一页的段序：各段的标题，没有标题时为空串。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<string> Titles(PageDocument document) =>
        [.. Segments(document).Select(segment => segment.Title ?? string.Empty)];

    /// <summary>一页的表格：表格段的表格，按段序。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageTable> Tables(PageDocument document) => Tables(Segments(document));

    /// <summary>一组段按段序取出的表格。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<PageTable> Tables(IEnumerable<PageSegment> segments) =>
        [.. segments.OfType<PageSegment.Table>().Select(segment => segment.Value)];

    /// <summary>一页的表格行：表格段的行，按段序。</summary>
    /// <param name="document">一页文档。</param>
    public static IReadOnlyList<PageTableRow> TableRows(PageDocument document) => TableRows(Segments(document));

    /// <summary>一组段按段序取出的表格行。</summary>
    /// <param name="segments">段序列。</param>
    public static IReadOnlyList<PageTableRow> TableRows(IEnumerable<PageSegment> segments) =>
        [.. segments.OfType<PageSegment.Table>().SelectMany(segment => segment.Value.Rows)];

    /// <summary>携带打开目标的下级页标识，按条目顺序。</summary>
    /// <param name="entries">条目。</param>
    public static IReadOnlyList<string> OpenTargets(IEnumerable<PageEntry> entries) =>
    [
        .. entries
            .Select(entry => entry.Action)
            .OfType<PageRowAction>()
            .Where(action => action.Action == PageAction.Open && action.Target is not null)
            .Select(action => action.Target!.Key),
    ];

    private static IEnumerable<PageLine> TextsOf(PageSegment segment) => segment switch
    {
        PageSegment.Text text => WithTitle(text.Title, text.Lines),
        PageSegment.Entries entries => WithTitle(
            entries.Title,
            entries.Values.Select(entry => new PageLine(entry.Text, entry.Tone))),
        PageSegment.Fields fields => fields.Values.Select(field => new PageLine(field.Text, field.Tone)),
        PageSegment.Tree tree => Flatten(tree.Value.Roots).Select(node => new PageLine(node, Tone.Normal)),
        PageSegment.Timeline timeline => timeline.Items.SelectMany(item =>
            new[] { new PageLine(item.Header, item.HeaderTone) }
                .Concat(BodyLines(item.Body).Select(line => new PageLine(line, item.BodyTone)))),
        _ => [],
    };

    private static string[] BodyLines(string body)
    {
        string[] lines = body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        return lines.Length > 1 && lines[^1].Length == 0 ? lines[..^1] : lines;
    }

    /// <summary>段的内容行：有段标题时标题先行。</summary>
    private static IEnumerable<PageLine> WithTitle(string? title, IEnumerable<PageLine> lines) =>
        title is { Length: > 0 }
            ? lines.Prepend(new PageLine(title, Tone.Section))
            : lines;

    private static IEnumerable<string> Flatten(IReadOnlyList<PageTreeNode> nodes) =>
        nodes.SelectMany(node => Flatten(node.Children).Prepend(node.Text));
}