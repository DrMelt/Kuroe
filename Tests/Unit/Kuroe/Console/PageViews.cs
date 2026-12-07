using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Tests;

/// <summary>测试用的一页读法：按块序把页面块序列的条目、字段、文案与树节点取出，供用例按块断言，
/// 不改断言语义。条目只取自清单条目块，字段只取自字段块，文案取自文本块、条目与字段自身的文本，
/// 树节点按层展开成一串文本。</summary>
internal static class PageViews
{
    /// <summary>一页的条目：清单条目块的条目本身，按块序。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<PageEntry> Entries(PageView view) => Entries(view.Blocks);

    /// <summary>一组块按块序取出的清单条目。</summary>
    /// <param name="blocks">块序列。</param>
    public static IReadOnlyList<PageEntry> Entries(IEnumerable<IPageBlock> blocks) =>
        [.. blocks.OfType<PageEntryBlock>().SelectMany(block => block.Entries)];

    /// <summary>一页的字段：字段块的字段，按块序。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<PageField> Fields(PageView view) => Fields(view.Blocks);

    /// <summary>一组块按块序取出的字段。</summary>
    /// <param name="blocks">块序列。</param>
    public static IReadOnlyList<PageField> Fields(IEnumerable<IPageBlock> blocks) =>
        [.. blocks.OfType<PageFieldBlock>().SelectMany(block => block.Fields)];

    /// <summary>一页的文案：文本块的内容行、清单条目、字段与树节点的文本，按块序。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<ContentLine> Texts(PageView view) => Texts(view.Blocks);

    /// <summary>一组块按块序取出的文案。</summary>
    /// <param name="blocks">块序列。</param>
    public static IReadOnlyList<ContentLine> Texts(IEnumerable<IPageBlock> blocks) => [.. blocks.SelectMany(TextsOf)];

    /// <summary>对话工作区的消息内容行，按消息顺序逐行展开。</summary>
    /// <param name="chat">对话工作区。</param>
    public static IReadOnlyList<ContentLine> Texts(PageChat chat) =>
        [.. chat.Messages.SelectMany(message => message.Lines)];

    /// <summary>一条消息的正文行：角色标题先行时为末行，没有角色标题时即唯一的一行。</summary>
    /// <param name="message">消息。</param>
    public static ContentLine Body(ChatMessage message) => message.Lines[^1];

    /// <summary>一页的树节点文本，按树的次序逐层展开。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<string> TreeTexts(PageView view) => TreeTexts(view.Blocks);

    /// <summary>一组块按块序取出的树节点文本。</summary>
    /// <param name="blocks">块序列。</param>
    public static IReadOnlyList<string> TreeTexts(IEnumerable<IPageBlock> blocks) =>
        [.. blocks.OfType<PageTreeBlock>().SelectMany(block => TreeTexts(block.Tree))];

    /// <summary>一棵树的节点文本，按树的次序逐层展开。</summary>
    /// <param name="tree">树。</param>
    public static IReadOnlyList<string> TreeTexts(PageTree tree) => [.. Flatten(tree.Roots)];

    /// <summary>一页的块序：各块的承载形态。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<PageBlockKind> Kinds(PageView view) => [.. view.Blocks.Select(block => block.Kind)];

    /// <summary>一页的表格：表格块的表格，按块序。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<PageTable> Tables(PageView view) => Tables(view.Blocks);

    /// <summary>一组块按块序取出的表格。</summary>
    /// <param name="blocks">块序列。</param>
    public static IReadOnlyList<PageTable> Tables(IEnumerable<IPageBlock> blocks) =>
        [.. blocks.OfType<PageTableBlock>().Select(block => block.Table)];

    /// <summary>一页的表格行：表格块的行，按块序。</summary>
    /// <param name="view">一页内容。</param>
    public static IReadOnlyList<PageTableRow> TableRows(PageView view) => TableRows(view.Blocks);

    /// <summary>一组块按块序取出的表格行。</summary>
    /// <param name="blocks">块序列。</param>
    public static IReadOnlyList<PageTableRow> TableRows(IEnumerable<IPageBlock> blocks) =>
        [.. blocks.OfType<PageTableBlock>().SelectMany(block => block.Table.Rows)];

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

    private static IEnumerable<ContentLine> TextsOf(IPageBlock block) => block switch
    {
        PageTextBlock text => WithTitle(text.Title, text.Lines),
        PageEntryBlock entries => WithTitle(
            entries.Title,
            entries.Entries.Select(entry => new ContentLine(entry.Text, entry.Tone))),
        PageFieldBlock fields => fields.Fields.Select(field => new ContentLine(field.Text, field.Tone)),
        PageTreeBlock tree => Flatten(tree.Tree.Roots).Select(node => new ContentLine(node, Tone.Normal)),
        _ => [],
    };

    /// <summary>块的内容行：有区块标题时标题先行。</summary>
    private static IEnumerable<ContentLine> WithTitle(string? title, IEnumerable<ContentLine> lines) =>
        title is { Length: > 0 }
            ? lines.Prepend(new ContentLine(title, Tone.Section))
            : lines;

    private static IEnumerable<string> Flatten(IReadOnlyList<PageTreeNode> nodes) =>
        nodes.SelectMany(node => Flatten(node.Children).Prepend(node.Text));
}