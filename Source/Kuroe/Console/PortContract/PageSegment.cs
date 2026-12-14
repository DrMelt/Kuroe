namespace Kuroe.Console.PortContract;

/// <summary>页面的一段：字段、文本、表格、树、条目或时间线，按段序纵向排列并留一行间隔。
/// 段只承载已经备好的内容，不含界面库类型、焦点、布局与命令含义；动作只挂在条目、表格行与树节点上。</summary>
internal abstract record PageSegment
{
    /// <summary>段标题，没有时为空。</summary>
    public string? Title { get; init; }

    /// <summary>该段占用的内容行数，用于按内容行数取高。</summary>
    public abstract int RowCount { get; }

    /// <summary>该段在条目、表格行与树节点上携带的动作。</summary>
    public abstract IEnumerable<PageRowAction> Actions { get; }

    /// <summary>字段段：标签与取值，交条目视图按行呈现，字段自身不带动作。</summary>
    /// <param name="Values">字段。</param>
    public sealed record Fields(IReadOnlyList<PageField> Values) : PageSegment
    {
        /// <inheritdoc/>
        public override int RowCount => Values.Count + TitleRowCount(this);

        /// <inheritdoc/>
        public override IEnumerable<PageRowAction> Actions => [];
    }

    /// <summary>文本段：可带段标题的若干内容行，交按行着色的文本视图。</summary>
    /// <param name="Lines">内容行。</param>
    public sealed record Text(IReadOnlyList<PageLine> Lines) : PageSegment
    {
        /// <summary>段的稳定标识，过程记录等由内容指定的文本段带标识。滚动位置由所在区域保持，不按该标识重置。</summary>
        public string? Key { get; init; }

        /// <summary>该段是否接受焦点。过程记录等长文本接受焦点，摘要与提示文本不接受焦点。</summary>
        public bool Focusable { get; init; }

        /// <inheritdoc/>
        public override int RowCount => Lines.Count + TitleRowCount(this);

        /// <inheritdoc/>
        public override IEnumerable<PageRowAction> Actions => [];
    }

    /// <summary>表格段：标准表格，渲染由界面库的标准表格视图承担。</summary>
    /// <param name="Value">表格。</param>
    public sealed record Table(PageTable Value) : PageSegment
    {
        /// <summary>是否随正文整体滚动。为假时表格保留自身视口，最后一个这样的段取满剩余高度。</summary>
        public bool ScrollsWithRegion { get; init; }

        /// <inheritdoc/>
        public override int RowCount => Value.Rows.Count + PageTable.HeaderRows + TitleRowCount(this);

        /// <inheritdoc/>
        public override IEnumerable<PageRowAction> Actions =>
            [.. Value.Rows.Select(row => row.Action).OfType<PageRowAction>()];
    }

    /// <summary>树段：层级由页面段给出，渲染由界面库的标准树视图承担。</summary>
    /// <param name="Value">树。</param>
    public sealed record Tree(PageTree Value) : PageSegment
    {
        /// <inheritdoc/>
        public override int RowCount => Count(Value.Roots) + TitleRowCount(this);

        /// <inheritdoc/>
        public override IEnumerable<PageRowAction> Actions =>
            [.. Walk(Value.Roots).Select(node => node.Action).OfType<PageRowAction>()];

        private static int Count(IReadOnlyList<PageTreeNode> nodes) => nodes.Sum(node => 1 + Count(node.Children));

        private static IEnumerable<PageTreeNode> Walk(IReadOnlyList<PageTreeNode> nodes) =>
            nodes.SelectMany(node => Walk(node.Children).Prepend(node));
    }

    /// <summary>时间线段：顺序排列的可折叠项保留自身视口并滚动，实际高度由承载视图给出。
    /// 项只承载头部与完整正文，展开与折叠状态由界面保存。</summary>
    /// <param name="Items">时间线项，按展示顺序。</param>
    public sealed record Timeline(IReadOnlyList<PageTimelineItem> Items) : PageSegment
    {
        /// <summary>时间线段的稳定标识，切换页面时据此重置展开与选中状态。</summary>
        public string? Key { get; init; }

        /// <inheritdoc/>
        public override int RowCount => Math.Max(1, Items.Count);

        /// <inheritdoc/>
        public override IEnumerable<PageRowAction> Actions => [];
    }

    /// <summary>条目段：可带段标题的一组条目，条目可以携带动作，交可聚焦的条目视图。</summary>
    /// <param name="Values">条目。</param>
    public sealed record Entries(IReadOnlyList<PageEntry> Values) : PageSegment
    {
        /// <inheritdoc/>
        public override int RowCount => Values.Count + TitleRowCount(this);

        /// <inheritdoc/>
        public override IEnumerable<PageRowAction> Actions =>
            [.. Values.Select(entry => entry.Action).OfType<PageRowAction>()];
    }

    /// <summary>段标题占用的行数：有标题时一行。</summary>
    /// <param name="segment">段。</param>
    private static int TitleRowCount(PageSegment segment) => segment.Title is { Length: > 0 } ? 1 : 0;
}