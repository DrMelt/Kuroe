using Kuroe.Console.Ports;

namespace Kuroe.Console.Views;

/// <summary>一块内容在区域里的落位：交给哪一类视图、按内容取高的行数、是否取满剩余高度、纵向起点从哪一侧起算。
/// 起点取上距时是自上而下的绝对行号，取下距时是自区域底部起的行数。</summary>
/// <param name="Block">块。</param>
/// <param name="Kind">承载该块的视图类别。</param>
/// <param name="Rows">块占用的内容行数。</param>
/// <param name="Fills">是否取满区域的剩余高度。</param>
/// <param name="FromBottom">是否自区域底部起算，否则自上而下起算。</param>
/// <param name="Top">自上而下的绝对行号，自底部起算时为 0。</param>
/// <param name="Bottom">自下而上的行数，自上而下起算时为 0。</param>
internal sealed record PageRegionSlot(
    IPageBlock Block,
    PageBlockKind Kind,
    int Rows,
    bool Fills,
    bool FromBottom,
    int Top,
    int Bottom);

/// <summary>一个区域的排布：块按块序纵向排列，块之间留一行间隔。
/// 保留自身视口的表格、可操作的树与表单中，最后一个取满剩余高度；随正文滚动的表格与只读树按内容行数取高。
/// 没有保留视口的块时，全部块按内容行数取高并由区域整体滚动；排在取满高度的块之后的块自区域底部起算。
/// 判定是纯函数，界面只在布局期取用结果，不在绘制期按常量假设。</summary>
internal static class PageRegionLayout
{
    /// <summary>相邻块之间留出的间隔行数。</summary>
    public const int GapRows = 1;

    /// <summary>取满高度的块占用的最小可读行数。</summary>
    public const int MinimumFillRows = 3;

    /// <summary>按块序给出各块的落位。块的行数默认取块自身的行数，可由实际承载视图覆盖。</summary>
    /// <param name="blocks">区域的块序列。</param>
    /// <param name="rows">各块的实际行数，未给出时取块自身的行数。</param>
    public static IReadOnlyList<PageRegionSlot> Plan(
        IReadOnlyList<IPageBlock> blocks,
        IReadOnlyList<int>? rows = null)
    {
        if (rows is not null && rows.Count != blocks.Count)
        {
            throw new ArgumentException("块的行数必须与块序列一一对应。", nameof(rows));
        }

        int flexible = -1;
        for (int index = 0; index < blocks.Count; index++)
        {
            if (Fills(blocks[index]))
            {
                flexible = index;
            }
        }

        int[] counts = [.. blocks.Select((block, index) => Math.Max(1, rows?[index] ?? block.RowCount))];
        List<PageRegionSlot> plan = [];
        int top = 0;
        for (int index = 0; index < blocks.Count; index++)
        {
            IPageBlock block = blocks[index];
            if (flexible < 0)
            {
                plan.Add(new PageRegionSlot(block, block.Kind, counts[index], Fills: false, FromBottom: false, top, Bottom: 0));
                top += counts[index] + GapRows;

                continue;
            }

            if (index < flexible)
            {
                plan.Add(new PageRegionSlot(block, block.Kind, counts[index], Fills: false, FromBottom: false, top, Bottom: 0));
                top += counts[index] + GapRows;

                continue;
            }

            int bottom = counts[(index + 1)..].Sum() + GapRows * (blocks.Count - index - 1);
            if (index == flexible)
            {
                plan.Add(new PageRegionSlot(block, block.Kind, counts[index], Fills: true, FromBottom: false, top, bottom));
                top += counts[index] + GapRows;

                continue;
            }

            plan.Add(new PageRegionSlot(block, block.Kind, counts[index], Fills: false, FromBottom: true, Top: 0, bottom));
        }

        return plan;
    }

    /// <summary>该块是否保留自身视口并争取取满剩余高度。随正文滚动的表格与只读树按内容行数取高。</summary>
    /// <param name="block">块。</param>
    private static bool Fills(IPageBlock block) => block switch
    {
        PageTableBlock table => !table.ScrollsWithRegion,
        PageTreeBlock tree => tree.Actions.Any(),
        PageFormBlock => true,
        _ => false,
    };

    /// <summary>该区域是否有可获得焦点的内容：有块即可聚焦区域整体滚动，块内的条目、表格、树与表单再按各自能力获得焦点。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public static bool HasFocusable(IReadOnlyList<IPageBlock> blocks) => blocks.Count > 0;

    /// <summary>区域按内容取高时占用的行数：按内容行数的块各算其行数并计入块间隔，取满高度的块取最小可读行数。
    /// 没有保留视口的块时内容由区域整体滚动，行数按全部块的自然高度给出。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public static int RowsOf(IReadOnlyList<IPageBlock> blocks)
    {
        IReadOnlyList<PageRegionSlot> plan = Plan(blocks);
        if (plan.Count == 0)
        {
            return 0;
        }

        if (plan.Any(slot => slot.Fills))
        {
            int fixedRows = plan.Where(slot => !slot.Fills).Sum(slot => Math.Max(1, slot.Rows));

            return fixedRows + MinimumFillRows + GapRows * Math.Max(0, plan.Count - 1);
        }

        PageRegionSlot last = plan[^1];

        return last.Top + last.Rows;
    }
}
