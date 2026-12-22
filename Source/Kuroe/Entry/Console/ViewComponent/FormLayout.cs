using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

/// <summary>表单中一个项的落位：标题行、内容起始行与内容行数。行号以表单内容区首行为零。</summary>
/// <param name="LabelRow">标题行。</param>
/// <param name="ContentRow">内容起始行。</param>
/// <param name="ContentRows">内容占用的行数。</param>
internal sealed record FormFieldSlot(int LabelRow, int ContentRow, int ContentRows);

/// <summary>表单的排布结果：逐项落位与内容总行数。</summary>
/// <param name="Slots">逐项落位，按项声明顺序。</param>
/// <param name="Rows">内容总行数。</param>
internal sealed record FormLayoutPlan(IReadOnlyList<FormFieldSlot> Slots, int Rows);

/// <summary>表单的多字段排布：每个项占一行标题与给定内容行数，内容总行数小于可见高度时保留空白，
/// 大于可见高度时由承载区滚动。多行输入的内容行数跟随文本行数，最少一行且没有上限。
/// 排布与滚动范围是纯函数，视图只在布局期取用结果。</summary>
internal static class FormLayout
{
    /// <summary>每个项的标题行数。</summary>
    public const int LabelRows = 1;

    /// <summary>每个项的内容占用的最小行数。</summary>
    public const int MinimumContentRows = 1;

    /// <summary>多行输入的最小内容行数。</summary>
    public const int MinimumMultilineRows = 1;

    /// <summary>多行输入按文本行数取内容行数，低于最小行数时取最小行数，没有上限。</summary>
    /// <param name="lines">文本行数。</param>
    public static int MultilineRows(int lines) => Math.Max(MinimumMultilineRows, lines);

    /// <summary>按声明顺序给出落位与内容总行数。</summary>
    /// <param name="items">表单项。</param>
    /// <param name="contentRows">每项的内容行数，按项声明顺序。</param>
    /// <param name="availableRows">承载区的可见行数。</param>
    public static FormLayoutPlan Plan(
        IReadOnlyList<FormItem> items,
        IReadOnlyList<int> contentRows,
        int availableRows)
    {
        if (contentRows.Count != items.Count)
        {
            throw new ArgumentException("内容行数必须与表单项一一对应。", nameof(contentRows));
        }

        List<FormFieldSlot> slots = [];
        int top = 0;
        for (int index = 0; index < items.Count; index++)
        {
            int labelRow = top++;
            int itemContentRows = Math.Max(MinimumContentRows, contentRows[index]);
            slots.Add(new FormFieldSlot(labelRow, top, itemContentRows));
            top += itemContentRows;
        }

        return new FormLayoutPlan(slots, Math.Max(top, Math.Max(0, availableRows)));
    }

    /// <summary>给出把一段内容带入可见范围的滚动偏移：内容顶部在上方时上移，底部在下方时下移，
    /// 内容高于可见区时对齐顶部，结果不越过内容首尾。</summary>
    /// <param name="current">当前滚动偏移。</param>
    /// <param name="top">内容的起始行。</param>
    /// <param name="rows">内容的行数。</param>
    /// <param name="viewportRows">可见行数。</param>
    /// <param name="contentRows">内容总行数。</param>
    public static int ScrollToShow(int current, int top, int rows, int viewportRows, int contentRows)
    {
        int offset = current;
        if (top < offset)
        {
            offset = top;
        }
        else if (top + rows > offset + viewportRows)
        {
            offset = rows > viewportRows ? top : top + rows - viewportRows;
        }

        int max = Math.Max(0, contentRows - Math.Max(0, viewportRows));

        return Math.Clamp(offset, 0, max);
    }
}
