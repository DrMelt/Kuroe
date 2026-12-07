using Terminal.Gui.Text;
using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Ports;

/// <summary>块的承载形态，决定交给哪一类视图。</summary>
internal enum PageBlockKind
{
    /// <summary>只读文本，交按行着色的文本视图。</summary>
    Text,

    /// <summary>标准表格，交标准表格视图。</summary>
    Table,

    /// <summary>标准树，交标准树视图。</summary>
    Tree,

    /// <summary>可聚焦的条目，交条目视图。</summary>
    Entries,

    /// <summary>可编辑表单，交表单视图。</summary>
    Form,
}

/// <summary>页面内容的一个块：只读文本、字段、清单条目、标准表格、标准树或可编辑表单。
/// 块按块序纵向排列，视图按块的信息形态选择；动作只挂在清单条目、表格行与树节点上。
/// 实现限定在本文件的六个块类型内，块的取值集合因而是封闭的。</summary>
internal interface IPageBlock
{
    /// <summary>该块交给哪一类视图。</summary>
    PageBlockKind Kind { get; }

    /// <summary>该块占用的内容行数，用于按内容行数取高。</summary>
    int RowCount { get; }

    /// <summary>该块在清单条目、表格行与树节点上携带的动作。</summary>
    IEnumerable<PageRowAction> Actions { get; }
}

/// <summary>只读文本块：可带区块标题的若干内容行，没有动作，交按行着色的文本视图。
/// 规模一类只有标题没有内容行时同样成立。</summary>
/// <param name="Lines">内容行。</param>
/// <param name="Title">区块标题，没有时为空。</param>
internal sealed record PageTextBlock(IReadOnlyList<ContentLine> Lines, string? Title = null) : IPageBlock
{
    /// <summary>块的稳定标识，过程记录等由内容指定的文本块带标识。滚动位置由所在区域保持，不按该标识重置。</summary>
    public string? Key { get; init; }

    /// <summary>该块是否接受焦点。过程记录等长文本接受焦点，摘要与提示文本不接受焦点。</summary>
    public bool Focusable { get; init; }

    /// <inheritdoc/>
    public PageBlockKind Kind => PageBlockKind.Text;

    /// <inheritdoc/>
    public int RowCount => Lines.Count + (Title is { Length: > 0 } ? 1 : 0);

    /// <inheritdoc/>
    public IEnumerable<PageRowAction> Actions => [];
}

/// <summary>字段块：标签与取值的若干行，交可聚焦的条目视图。</summary>
/// <param name="Fields">字段。</param>
/// <param name="Title">区块标题，没有时为空。</param>
internal sealed record PageFieldBlock(IReadOnlyList<PageField> Fields, string? Title = null) : IPageBlock
{
    /// <inheritdoc/>
    public PageBlockKind Kind => PageBlockKind.Entries;

    /// <inheritdoc/>
    public int RowCount => Fields.Count + (Title is { Length: > 0 } ? 1 : 0);

    /// <inheritdoc/>
    public IEnumerable<PageRowAction> Actions => [];

    /// <summary>把字段转成条目视图的内容，标签按同块内最宽标签对齐，字段自身不带动作。</summary>
    public IReadOnlyList<PageEntry> Entries()
    {
        int width = Fields.Count == 0 ? 0 : Fields.Max(field => field.Label.GetColumns());

        return [.. Fields.Select(field =>
            new PageEntry(null, $"{Pad(field.Label, width)}：{field.Value}", field.Tone))];
    }

    private static string Pad(string label, int width)
    {
        int columns = label.GetColumns();

        return columns >= width ? label : label + new string(' ', width - columns);
    }
}

/// <summary>清单条目块：可带区块标题的一组条目，条目可以携带动作，交可聚焦的条目视图。</summary>
/// <param name="Entries">条目。</param>
/// <param name="Title">区块标题，没有时为空。</param>
internal sealed record PageEntryBlock(IReadOnlyList<PageEntry> Entries, string? Title = null) : IPageBlock
{
    /// <inheritdoc/>
    public PageBlockKind Kind => PageBlockKind.Entries;

    /// <inheritdoc/>
    public int RowCount => Entries.Count + (Title is { Length: > 0 } ? 1 : 0);

    /// <inheritdoc/>
    public IEnumerable<PageRowAction> Actions => [.. Entries.Select(entry => entry.Action).OfType<PageRowAction>()];
}

/// <summary>表单块：可编辑字段与只读项按声明顺序排布，交表单视图；块本身不携带行动作。</summary>
/// <param name="Form">表单。</param>
internal sealed record PageFormBlock(PageForm Form) : IPageBlock
{
    /// <inheritdoc/>
    public PageBlockKind Kind => PageBlockKind.Form;

    /// <inheritdoc/>
    public int RowCount => Form.Items.Count * 2 + 2;

    /// <inheritdoc/>
    public IEnumerable<PageRowAction> Actions => [];
}

/// <summary>页面表单：稳定标识、标题、项、提交命令与提交提示。稳定标识相同即沿用同一份输入，
/// 提交失败与刷新不丢失已填内容，切换流程或重新进入时标识变化即重建。</summary>
/// <param name="Key">稳定标识。</param>
/// <param name="Title">表单标题。</param>
/// <param name="Items">可编辑字段与只读项，按声明顺序。</param>
/// <param name="Submit">提交表单的页面命令。</param>
/// <param name="Hint">提交提示。</param>
internal sealed record PageForm(
    string Key,
    string Title,
    IReadOnlyList<FormItem> Items,
    PageCommand Submit,
    string Hint);

/// <summary>标准表格块：表格页的持久内容由页面内容给出，渲染由界面库的标准表格视图承担。
/// 表格可以带分区标题，也可以声明随正文滚动；未声明时表格保留自身视口，最后一个这样的块取满剩余高度。</summary>
/// <param name="Table">表格。</param>
internal sealed record PageTableBlock(PageTable Table) : IPageBlock
{
    /// <summary>标准表格视图的表头占用行数：表头上横线、表头文字与表头下横线。</summary>
    public const int HeaderRows = 3;

    /// <summary>分区标题，没有时为空。</summary>
    public string? Title { get; init; }

    /// <summary>是否随正文整体滚动。为假时表格保留自身视口，最后一个这样的块取满剩余高度。</summary>
    public bool ScrollsWithRegion { get; init; }

    /// <inheritdoc/>
    public PageBlockKind Kind => PageBlockKind.Table;

    /// <inheritdoc/>
    public int RowCount => Table.Rows.Count + HeaderRows + (Title is { Length: > 0 } ? 1 : 0);

    /// <inheritdoc/>
    public IEnumerable<PageRowAction> Actions =>
        [.. Table.Rows.Select(row => row.Action).OfType<PageRowAction>()];
}

/// <summary>标准树块：树的层级由页面内容给出，渲染由界面库的标准树视图承担。</summary>
/// <param name="Tree">树。</param>
internal sealed record PageTreeBlock(PageTree Tree) : IPageBlock
{
    /// <inheritdoc/>
    public PageBlockKind Kind => PageBlockKind.Tree;

    /// <inheritdoc/>
    public int RowCount => Count(Tree.Roots);

    /// <inheritdoc/>
    public IEnumerable<PageRowAction> Actions =>
        [.. Walk(Tree.Roots).Select(node => node.Action).OfType<PageRowAction>()];

    private static int Count(IReadOnlyList<PageTreeNode> nodes) => nodes.Sum(node => 1 + Count(node.Children));

    private static IEnumerable<PageTreeNode> Walk(IReadOnlyList<PageTreeNode> nodes) =>
        nodes.SelectMany(node => Walk(node.Children).Prepend(node));
}

/// <summary>清单条目：可选稳定标识、文本、色调与可选动作。带稳定标识的条目在刷新后按标识复原选中项。
/// 区块标题、提示与只读详情没有动作；条目携带动作后可以由界面直接激活。</summary>
/// <param name="Key">稳定标识，没有时为空。</param>
/// <param name="Text">条目文本。</param>
/// <param name="Tone">呈现色调。</param>
/// <param name="Action">条目的动作，没有时为只读条目。</param>
internal sealed record PageEntry(string? Key, string Text, Tone Tone, PageRowAction? Action = null)
{
    /// <summary>把只读内容行转成没有动作的条目。</summary>
    /// <param name="line">内容行。</param>
    public static PageEntry From(ContentLine line) => new(null, line.Text, line.Tone);

    /// <summary>没有动作的条目。</summary>
    /// <param name="text">条目文本。</param>
    /// <param name="tone">呈现色调。</param>
    public static PageEntry Plain(string text, Tone tone) => new(null, text, tone);

    /// <summary>打开目标页的条目，稳定标识取目标页的标识。</summary>
    /// <param name="text">条目文本。</param>
    /// <param name="tone">呈现色调。</param>
    /// <param name="target">目标页。</param>
    public static PageEntry Open(string text, Tone tone, PageDescriptor target) =>
        new(target.Key, text, tone, PageRowAction.Open(target));

    /// <summary>执行一条页面命令的条目。</summary>
    /// <param name="text">条目文本。</param>
    /// <param name="tone">呈现色调。</param>
    /// <param name="command">页面命令。</param>
    /// <param name="afterRoot">命令完成后进入的主菜单入口，没有后续导航时为空。</param>
    public static PageEntry Command(
        string text,
        Tone tone,
        PageCommand command,
        string? afterRoot = null) =>
        new(null, text, tone, PageRowAction.Run(command, afterRoot));
}

/// <summary>字段块的一行：标签、取值与呈现色调。</summary>
/// <param name="Label">字段标签。</param>
/// <param name="Value">字段取值。</param>
/// <param name="Tone">呈现色调。</param>
internal sealed record PageField(string Label, string Value, Tone Tone)
{
    /// <summary>字段的一行文本：标签与取值。</summary>
    public string Text => $"{Label}：{Value}";

    /// <summary>转成没有动作的条目，供可聚焦的条目视图承载。</summary>
    public PageEntry ToEntry() => new(null, Text, Tone);
}