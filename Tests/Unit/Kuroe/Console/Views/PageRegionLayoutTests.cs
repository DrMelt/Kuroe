using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>区域的构成：块按块序纵向排列并留出一行间隔。表格、可操作的树与表单保留自身视口，
/// 最后一个取满剩余高度；其余块按内容行数取高，没有保留视口的块时由区域整体滚动。判定是纯函数。</summary>
public sealed class PageRegionLayoutTests
{
    [Fact(DisplayName = "块按内容行数排列，块之间留一行间隔")]
    public void Blocks_stack_at_their_content_height_with_a_gap()
    {
        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(
        [
            Text("一", "二"),
            new PageFieldBlock(
            [
                new PageField("标签", "取值", Tone.Normal),
                new PageField("另一", "取值", Tone.Normal),
            ]),
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]),
        ]);

        Assert.Equal([0, 3, 6], plan.Select(slot => slot.Top));
        Assert.Equal([2, 2, 1], plan.Select(slot => slot.Rows));
        Assert.DoesNotContain(plan, slot => slot.Fills);
        Assert.Equal(7, PageRegionLayout.RowsOf(
        [
            Text("一", "二"),
            new PageFieldBlock(
            [
                new PageField("标签", "取值", Tone.Normal),
                new PageField("另一", "取值", Tone.Normal),
            ]),
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]),
        ]));
    }

    [Fact(DisplayName = "表格保留自身视口时取满剩余高度")]
    public void A_table_keeps_its_own_viewport()
    {
        PageTableBlock table = new(new PageTable(["列"], [new PageTableRow(["值"])]));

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
        PageTableBlock table = new(new PageTable(["列"], [new PageTableRow(["值"])]))
        {
            ScrollsWithRegion = true,
        };

        PageRegionSlot slot = Assert.Single(PageRegionLayout.Plan([table]));

        Assert.False(slot.Fills);
        Assert.Equal(table.RowCount, slot.Rows);
        Assert.Equal(table.RowCount, PageRegionLayout.RowsOf([table]));
    }

    [Fact(DisplayName = "可操作的树与表单取满剩余高度，只读树按内容行数取高")]
    public void Only_an_actionable_tree_and_a_form_fill()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageTreeBlock actionable = new(new PageTree([new PageTreeNode("根", [], action)]));
        PageTreeBlock readOnly = new(new PageTree([new PageTreeNode("根", [])]));
        PageFormBlock form = new(new PageForm(
            "key",
            "标题",
            [new FormField("字段")],
            PageCommand.SubmitDraft,
            "提示"));

        Assert.True(Assert.Single(PageRegionLayout.Plan([actionable])).Fills);
        Assert.False(Assert.Single(PageRegionLayout.Plan([readOnly])).Fills);
        Assert.True(Assert.Single(PageRegionLayout.Plan([form])).Fills);
    }

    [Fact(DisplayName = "取满高度的块之后的块自区域底部起算")]
    public void Blocks_after_the_filling_block_are_anchored_to_the_bottom()
    {
        PageTableBlock table = new(new PageTable(["列"], [new PageTableRow(["值"])]));
        PageTextBlock text = Text("后续");

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan([table, text]);

        Assert.True(plan[0].Fills);
        Assert.Equal(0, plan[0].Top);
        Assert.Equal(text.RowCount + PageRegionLayout.GapRows, plan[0].Bottom);
        Assert.False(plan[1].Fills);
        Assert.True(plan[1].FromBottom);
        Assert.Equal(0, plan[1].Bottom);
    }

    [Fact(DisplayName = "块的实际行数可以覆盖块自身的行数")]
    public void Actual_rows_can_override_the_block_rows()
    {
        IPageBlock entries = new PageEntryBlock(
            [PageEntry.Plain("甲", Tone.Normal), PageEntry.Plain("乙", Tone.Normal)]);

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan([entries], [5]);

        Assert.Equal(5, Assert.Single(plan).Rows);
        Assert.Equal(2, PageRegionLayout.RowsOf([entries]));
        Assert.Equal(6, PageRegionLayout.Plan([entries, entries], [5, 1])[1].Top);
    }

    [Fact(DisplayName = "行数与块序列不一致时拒绝排布")]
    public void Mismatched_rows_are_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            PageRegionLayout.Plan([new PageEntryBlock([])], [1, 2]));
    }

    [Fact(DisplayName = "空区域没有块，行数为零")]
    public void An_empty_region_takes_no_rows()
    {
        Assert.Empty(PageRegionLayout.Plan([]));
        Assert.Equal(0, PageRegionLayout.RowsOf([]));
        Assert.False(PageRegionLayout.HasFocusable([]));
    }

    [Fact(DisplayName = "有块即可聚焦")]
    public void Any_block_makes_the_region_focusable()
    {
        Assert.True(PageRegionLayout.HasFocusable([Text("一")]));
        Assert.True(PageRegionLayout.HasFocusable([new PageTableBlock(new PageTable([], []))]));
        Assert.True(PageRegionLayout.HasFocusable([new PageTreeBlock(new PageTree([]))]));
    }

    private static PageTextBlock Text(params string[] lines) =>
        new([.. lines.Select(line => new ContentLine(line, Tone.Normal))]);
}