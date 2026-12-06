using Kuroe.Console.Ports;

namespace Kuroe.Console.Views;

/// <summary>一块内容在区域里的落位：交给哪一类视图、是否取满剩余高度、纵向起点从哪一侧起算。
/// 起点取上距时是自上而下的绝对行号，取下距时是自区域底部起的行数。</summary>
/// <param name="Block">块。</param>
/// <param name="Kind">承载该块的视图类别。</param>
/// <param name="Fills">是否取满区域的剩余高度。</param>
/// <param name="FromBottom">是否自区域底部起算，否则自上而下起算。</param>
/// <param name="Top">自上而下的绝对行号，自底部起算时为 0。</param>
/// <param name="Bottom">自下而上的行数，自上而下起算时为 0。</param>
internal sealed record PageRegionSlot(
    IPageBlock Block,
    PageBlockKind Kind,
    bool Fills,
    bool FromBottom,
    int Top,
    int Bottom);

/// <summary>一个区域的排布：块按块序纵向排列，块之间留一行间隔。
/// 保留自身视口的表格、可操作的树与表单中，最后一个取满剩余高度；随正文滚动的表格与只读树按内容行数取高。
/// 其余区域由区域整体滚动，块按内容行数取高，排在取满高度的块之后的块自区域底部起算。
/// 判定是纯函数，界面只在布局期取用结果，不在绘制期按常量假设。</summary>
internal static class PageRegionLayout
{
    /// <summary>相邻块之间留出的间隔行数。</summary>
    public const int GapRows = 1;

    /// <summary>按块序给出各块的落位。没有表格、树或表单块时全部按内容取高，由区域整体滚动。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public static IReadOnlyList<PageRegionSlot> Plan(IReadOnlyList<IPageBlock> blocks)
    {
        int flexible = -1;
        for (int index = 0; index < blocks.Count; index++)
        {
            if (Fills(blocks[index]))
            {
                flexible = index;
            }
        }

        int[] rows = [.. blocks.Select(block => Math.Max(1, block.RowCount))];
        List<PageRegionSlot> plan = [];
        int top = 0;
        for (int index = 0; index < blocks.Count; index++)
        {
            IPageBlock block = blocks[index];
            if (flexible < 0)
            {
                plan.Add(new PageRegionSlot(
                    block,
                    block.Kind,
                    Fills: false,
                    FromBottom: false,
                    Top: top,
                    Bottom: 0));
                top += rows[index] + GapRows;

                continue;
            }

            if (index > flexible)
            {
                plan.Add(new PageRegionSlot(
                    block,
                    block.Kind,
                    Fills: false,
                    FromBottom: true,
                    Top: 0,
                    Bottom: rows[(index + 1)..].Sum() + GapRows * (blocks.Count - index - 1)));

                continue;
            }

            plan.Add(new PageRegionSlot(
                block,
                block.Kind,
                index == flexible,
                FromBottom: false,
                Top: top,
                Bottom: index == flexible
                    ? rows[(index + 1)..].Sum() + GapRows * (blocks.Count - index - 1)
                    : 0));
            top += rows[index] + (index < blocks.Count - 1 ? GapRows : 0);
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

    /// <summary>该区域是否有可操作的块：清单条目、表格行或树节点携带动作。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public static bool HasActionable(IReadOnlyList<IPageBlock> blocks) =>
        blocks.Any(block => block.Actions.Any());

    /// <summary>该区域是否有可聚焦的项：字段块、清单条目块或表单块。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public static bool HasEntries(IReadOnlyList<IPageBlock> blocks) =>
        blocks.Any(block => block.Kind is PageBlockKind.Entries or PageBlockKind.Form);

    /// <summary>该区域是否有可获得焦点的内容：有块即可聚焦区域整体滚动，块内的条目、表格、树与表单再按各自能力获得焦点。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public static bool HasFocusable(IReadOnlyList<IPageBlock> blocks) => blocks.Count > 0;

    /// <summary>取满高度的块占用的最小可读行数。</summary>
    public const int MinimumFillRows = 3;

    /// <summary>详情区高度上限占可用高度的分母中的份数。</summary>
    public const int DetailShare = 2;

    /// <summary>详情区高度上限占可用高度的分母。</summary>
    public const int DetailShareBase = 5;

    /// <summary>详情区出现时主内容保底可读的行数。</summary>
    public const int MinimumMainRows = 5;

    /// <summary>详情区占用的行数：内容行数加上下边框，上限为可用高度的固定比例，
    /// 同时为主内容留出保底可读行数；详情区为空或可用高度不足时为零，即收起且不占位。
    /// 判定是纯函数，布局期按实际可用高度取用。</summary>
    /// <param name="available">主内容与详情区共用的可用行数。</param>
    /// <param name="blocks">详情区的块序列。</param>
    public static int DetailRowsOf(int available, IReadOnlyList<IPageBlock> blocks)
    {
        if (blocks.Count == 0 || available <= 0)
        {
            return 0;
        }

        int capped = Math.Min(available * DetailShare / DetailShareBase, available - MinimumMainRows);
        if (capped < PageLabels.FrameRows + 1)
        {
            return 0;
        }

        return Math.Min(RowsOf(blocks) + PageLabels.FrameRows, capped);
    }

    /// <summary>区域按内容取高时占用的行数：按内容行数的块各算其行数并计入块间隔，取满高度的块取最小可读行数。
    /// 没有表格、树或表单块时内容由区域整体滚动，行数按全部块的自然高度给出。</summary>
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
            int fixedRows = plan.Where(slot => !slot.Fills).Sum(slot => Math.Max(1, slot.Block.RowCount));

            return fixedRows + MinimumFillRows + GapRows * Math.Max(0, plan.Count - 1);
        }

        PageRegionSlot last = plan[^1];

        return last.Top + Math.Max(1, last.Block.RowCount);
    }
}
