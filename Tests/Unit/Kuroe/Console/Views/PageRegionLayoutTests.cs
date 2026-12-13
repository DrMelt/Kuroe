using Kuroe.Console.Input;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>区域的构成：段按段序纵向排列并留出一行间隔。保留自身视口的表格、时间线与表单取满剩余高度，
/// 其余段按内容行数取高，没有保留视口的段时由区域整体滚动。判定是纯函数。</summary>
public sealed class PageRegionLayoutTests
{
    [Fact(DisplayName = "段按内容行数排列，段之间留一行间隔")]
    public void Segments_stack_at_their_content_height_with_a_gap()
    {
        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(
        [
            Text("一", "二"),
            new PageSegment.Fields(
            [
                new PageField("标签", "取值", Tone.Normal),
                new PageField("另一", "取值", Tone.Normal),
            ]),
            new PageSegment.Entries([PageEntry.Plain("甲", Tone.Normal)]),
        ]);

        Assert.Equal([0, 3, 6], plan.Select(slot => slot.Top));
        Assert.Equal([2, 2, 1], plan.Select(slot => slot.Rows));
        Assert.DoesNotContain(plan, slot => slot.Fills);
        Assert.Equal(7, PageRegionLayout.RowsOf(
        [
            Text("一", "二"),
            new PageSegment.Fields(
            [
                new PageField("标签", "取值", Tone.Normal),
                new PageField("另一", "取值", Tone.Normal),
            ]),
            new PageSegment.Entries([PageEntry.Plain("甲", Tone.Normal)]),
        ]));
    }

    [Fact(DisplayName = "表格保留自身视口时取满剩余高度")]
    public void A_table_keeps_its_own_viewport()
    {
        PageSegment.Table table = new(new PageTable(["列"], [new PageTableRow(["值"])]));

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan([table]);

        PageRegionSlot slot = Assert.Single(plan);
        Assert.True(slot.Fills);
        Assert.Equal(table.RowCount, slot.Rows);
        Assert.Equal(0, slot.Top);
        Assert.Equal(0, slot.Bottom);
        Assert.Equal(PageRegionLayout.MinimumFillRows, PageRegionLayout.RowsOf([table]));
    }

    [Fact(DisplayName = "表格声明随正文滚动时按内容行数取高")]
    public void A_table_can_scroll_with_the_region()
    {
        PageSegment.Table table = new(new PageTable(["列"], [new PageTableRow(["值"])]))
        {
            ScrollsWithRegion = true,
        };

        PageRegionSlot slot = Assert.Single(PageRegionLayout.Plan([table]));

        Assert.False(slot.Fills);
        Assert.Equal(table.RowCount, slot.Rows);
        Assert.Equal(table.RowCount, PageRegionLayout.RowsOf([table]));
    }

    [Fact(DisplayName = "时间线保留自身视口并取满剩余高度")]
    public void A_timeline_keeps_its_own_viewport()
    {
        PageSegment.Timeline timeline = new(
            [new PageTimelineItem("一", "头部", "正文", Tone.Normal, Tone.Normal, Expanded: false)]);

        PageRegionSlot slot = Assert.Single(PageRegionLayout.Plan([timeline]));

        Assert.True(slot.Fills);
        Assert.Equal(timeline.RowCount, slot.Rows);
        Assert.Equal(PageRegionLayout.MinimumFillRows, PageRegionLayout.RowsOf([timeline]));
    }

    [Fact(DisplayName = "只读树按内容行数取高，表单取满剩余高度")]
    public void Only_a_form_fills_after_the_segments()
    {
        PageSegment.Tree tree = new(new PageTree([new PageTreeNode("根", [])]));
        PageForm form = new("key", "标题", [new FormField("字段")], PageCommand.SubmitDraft, "提示");
        Assert.NotNull(form);

        Assert.False(Assert.Single(PageRegionLayout.Plan([tree])).Fills);
        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan([tree], fillsTail: true);

        Assert.Equal(2, plan.Count);
        Assert.False(plan[0].Fills);
        Assert.True(plan[1].Fills);
        Assert.Null(plan[1].Segment);
    }

    [Fact(DisplayName = "取满高度的项之后的段自区域底部起算")]
    public void Segments_after_the_filling_item_are_anchored_to_the_bottom()
    {
        PageSegment.Table table = new(new PageTable(["列"], [new PageTableRow(["值"])]));
        PageSegment text = Text("后续");

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan([table, text]);

        Assert.True(plan[0].Fills);
        Assert.Equal(0, plan[0].Top);
        Assert.Equal(text.RowCount + PageRegionLayout.GapRows, plan[0].Bottom);
        Assert.False(plan[1].Fills);
        Assert.True(plan[1].FromBottom);
        Assert.Equal(0, plan[1].Bottom);
    }

    [Fact(DisplayName = "段的实际行数可以覆盖段自身的行数")]
    public void Actual_rows_can_override_the_segment_rows()
    {
        PageSegment entries = new PageSegment.Entries(
            [PageEntry.Plain("甲", Tone.Normal), PageEntry.Plain("乙", Tone.Normal)]);

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan([entries], [5]);

        Assert.Equal(5, Assert.Single(plan).Rows);
        Assert.Equal(2, PageRegionLayout.RowsOf([entries]));
        Assert.Equal(6, PageRegionLayout.Plan([entries, entries], [5, 1])[1].Top);
    }

    [Fact(DisplayName = "行数与段序列不一致时拒绝排布")]
    public void Mismatched_rows_are_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            PageRegionLayout.Plan([new PageSegment.Entries([])], [1, 2]));
    }

    [Fact(DisplayName = "空区域没有段，行数为零")]
    public void An_empty_region_takes_no_rows()
    {
        Assert.Empty(PageRegionLayout.Plan([]));
        Assert.Equal(0, PageRegionLayout.RowsOf([]));
        Assert.False(PageRegionLayout.HasFocusable([]));
    }

    [Fact(DisplayName = "有段或有表单即可聚焦")]
    public void Any_segment_or_form_makes_the_region_focusable()
    {
        Assert.True(PageRegionLayout.HasFocusable([Text("一")]));
        Assert.True(PageRegionLayout.HasFocusable([new PageSegment.Table(new PageTable([], []))]));
        Assert.True(PageRegionLayout.HasFocusable([new PageSegment.Tree(new PageTree([]))]));
        Assert.True(PageRegionLayout.HasFocusable([], fillsTail: true));
    }

    private static PageSegment.Text Text(params string[] lines) =>
        new([.. lines.Select(PageLine.Plain)]);
}