using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

/// <summary>一个段在区域里的落位：按内容取高的行数、是否取满剩余高度、纵向起点从哪一侧起算。
/// 起点取上距时是自上而下的绝对行号，取下距时是自区域底部起的行数。
/// 表单页面的表单排在段之后，落位的段为空。</summary>
/// <param name="Segment">段，表单页面的表单落位为空。</param>
/// <param name="Rows">占用的内容行数。</param>
/// <param name="Fills">是否取满区域的剩余高度。</param>
/// <param name="FromBottom">是否自区域底部起算，否则自上而下起算。</param>
/// <param name="Top">自上而下的绝对行号，自底部起算时为 0。</param>
/// <param name="Bottom">自下而上的行数，自上而下起算时为 0。</param>
internal sealed record PageRegionSlot(
    PageSegment? Segment,
    int Rows,
    bool Fills,
    bool FromBottom,
    int Top,
    int Bottom);

/// <summary>一个区域的排布：段按段序纵向排列，段之间留一行间隔；表单页面的表单排在段之后并取满剩余高度。
/// 保留自身视口的表格与时间线中，最后一个取满剩余高度；随正文滚动的表格与只读树按内容行数取高。
/// 没有保留视口的段时，全部段按内容行数取高并由区域整体滚动；排在取满高度之后的自区域底部起算。
/// 判定是纯函数，界面只在布局期取用结果，不在绘制期按常量假设。</summary>
internal static class PageRegionLayout
{
    /// <summary>相邻段之间留出的间隔行数。</summary>
    public const int GapRows = 1;

    /// <summary>取满高度的段占用的最小可读行数。</summary>
    public const int MinimumFillRows = 3;

    /// <summary>按段序给出各段的落位。段的行数默认取段自身的行数，可由实际承载视图覆盖。
    /// 表单页面把表单作为段之后的取满高度项，落位的段为空。</summary>
    /// <param name="segments">区域的段序列。</param>
    /// <param name="rows">各段的实际行数，未给出时取段自身的行数。</param>
    /// <param name="fillsTail">段之后是否有取满高度的表单。</param>
    public static IReadOnlyList<PageRegionSlot> Plan(
        IReadOnlyList<PageSegment> segments,
        IReadOnlyList<int>? rows = null,
        bool fillsTail = false)
    {
        if (rows is not null && rows.Count != segments.Count)
        {
            throw new ArgumentException("段的行数必须与段序列一一对应。", nameof(rows));
        }

        int count = segments.Count + (fillsTail ? 1 : 0);
        int flexible = -1;
        for (int index = 0; index < count; index++)
        {
            if (Fills(segments, index, fillsTail))
            {
                flexible = index;
            }
        }

        int[] counts = [.. Enumerable.Range(0, count).Select(index =>
            index < segments.Count ? Math.Max(1, rows?[index] ?? segments[index].RowCount) : 0)];
        List<PageRegionSlot> plan = [];
        int top = 0;
        for (int index = 0; index < count; index++)
        {
            PageSegment? segment = index < segments.Count ? segments[index] : null;
            if (flexible < 0 || index < flexible)
            {
                plan.Add(new PageRegionSlot(segment, counts[index], Fills: false, FromBottom: false, top, Bottom: 0));
                top += counts[index] + GapRows;

                continue;
            }

            int bottom = counts[(index + 1)..].Sum() + GapRows * (count - index - 1);
            if (index == flexible)
            {
                plan.Add(new PageRegionSlot(segment, counts[index], Fills: true, FromBottom: false, top, bottom));
                top += counts[index] + GapRows;

                continue;
            }

            plan.Add(new PageRegionSlot(segment, counts[index], Fills: false, FromBottom: true, Top: 0, bottom));
        }

        return plan;
    }

    /// <summary>该段是否保留自身视口并争取取满剩余高度。随正文滚动的表格按内容行数取高，
    /// 时间线保留自身视口并滚动，表单必定取满。</summary>
    /// <param name="segments">区域的段序列。</param>
    /// <param name="index">段序里的位置。</param>
    /// <param name="fillsTail">段之后是否有取满高度的表单。</param>
    private static bool Fills(IReadOnlyList<PageSegment> segments, int index, bool fillsTail) =>
        index >= segments.Count
            ? fillsTail
            : segments[index] is PageSegment.Timeline
                || segments[index] is PageSegment.Table table && !table.ScrollsWithRegion;

    /// <summary>该区域是否有可获得焦点的内容：有段或表单即可聚焦区域整体滚动，段内的条目、表格与树再按各自能力获得焦点。</summary>
    /// <param name="segments">区域的段序列。</param>
    /// <param name="fillsTail">段之后是否有取满高度的表单。</param>
    public static bool HasFocusable(IReadOnlyList<PageSegment> segments, bool fillsTail = false) =>
        segments.Count > 0 || fillsTail;

    /// <summary>区域按内容取高时占用的行数：按内容行数的段各算其行数并计入段间隔，取满高度的项取最小可读行数。
    /// 没有保留视口的段时内容由区域整体滚动，行数按全部段的自然高度给出。</summary>
    /// <param name="segments">区域的段序列。</param>
    /// <param name="fillsTail">段之后是否有取满高度的表单。</param>
    public static int RowsOf(IReadOnlyList<PageSegment> segments, bool fillsTail = false)
    {
        IReadOnlyList<PageRegionSlot> plan = Plan(segments, null, fillsTail);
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
