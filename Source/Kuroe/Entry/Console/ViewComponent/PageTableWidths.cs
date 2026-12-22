using Kuroe.Presentation.Contract;
using Terminal.Gui.Text;
using Terminal.Gui.Views;

namespace Kuroe.Console.ViewComponent;

/// <summary>表格列宽的分配：按表头与单元格的最大显示宽度给出期望宽度，再按可见宽度收缩。
/// 期望宽度限制在标准表格视图的单列上限内，收缩时优先压缩长列，短列保持自然宽度。</summary>
internal static class PageTableWidths
{
    /// <summary>长列收缩后的最小宽度。</summary>
    public const int MinimumColumnWidth = 8;

    /// <summary>列宽上限，与标准表格视图的单列上限一致。</summary>
    public const int MaximumColumnWidth = TableView.DEFAULT_MAX_CELL_WIDTH;

    /// <summary>单元格左右留白合计的列数。</summary>
    private const int CellPadding = 2;

    /// <summary>按表头与单元格的最大显示宽度给出每列的期望宽度。</summary>
    /// <param name="columns">列名。</param>
    /// <param name="rows">表格行。</param>
    public static IReadOnlyList<int> Desired(IReadOnlyList<string> columns, IReadOnlyList<PageTableRow> rows)
    {
        return
        [
            .. columns.Select((column, index) =>
            {
                int cell = rows.Count == 0
                    ? 0
                    : rows.Max(row => index < row.Cells.Count ? row.Cells[index].GetColumns() : 0);

                return Math.Min(MaximumColumnWidth, Math.Max(column.GetColumns(), cell) + CellPadding);
            }),
        ];
    }

    /// <summary>按可见宽度收缩期望宽度。总宽按列宽加列间分隔线计算，可见宽度不足时返回各列的最小宽度。</summary>
    /// <param name="desired">每列的期望宽度。</param>
    /// <param name="available">表格可见宽度。</param>
    public static IReadOnlyList<int> Fit(IReadOnlyList<int> desired, int available)
    {
        if (desired.Count == 0)
        {
            return [];
        }

        int count = desired.Count;
        int[] targets = [.. desired.Select(width => Math.Clamp(width, 1, MaximumColumnWidth))];
        int[] minima = [.. targets.Select(width => Math.Min(width, MinimumColumnWidth))];
        int usable = available - (count + 1);
        if (usable <= minima.Sum())
        {
            return minima;
        }

        int[] widths = [.. targets];
        if (widths.Sum() <= usable)
        {
            return widths;
        }

        int fixedWidth = minima.Sum();
        int extraTotal = 0;
        for (int index = 0; index < count; index++)
        {
            extraTotal += widths[index] - minima[index];
        }

        if (extraTotal <= 0)
        {
            return minima;
        }

        int remaining = usable - fixedWidth;
        for (int index = 0; index < count; index++)
        {
            int extra = widths[index] - minima[index];
            widths[index] = minima[index] + (int)((long)remaining * extra / extraTotal);
        }

        int leftover = usable - widths.Sum();
        for (int index = 0; index < count && leftover > 0; index++)
        {
            int room = targets[index] - widths[index];
            int added = Math.Min(room, leftover);
            widths[index] += added;
            leftover -= added;
        }

        return widths;
    }
}
