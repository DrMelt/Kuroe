using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>区域的构成：块按块序纵向排列并留出间隔，只有表格、可操作的树与表单保留自己的视口，
/// 其余块由区域整体滚动；详情区为空时高度为零且不占位。判定是纯函数。</summary>
public sealed class PageRegionLayoutTests
{
    [Fact(DisplayName = "单块文本不取满高度，按内容行数计高")]
    public void A_single_text_block_keeps_its_row_count()
    {
        PageRegionSlot slot = Assert.Single(PageRegionLayout.Plan([Text("一", "二")]));

        Assert.False(slot.Fills);
        Assert.Equal(PageBlockKind.Text, slot.Kind);
        Assert.Equal(0, slot.Top);
        Assert.Equal(2, PageRegionLayout.RowsOf([Text("一", "二")]));
    }

    [Fact(DisplayName = "最后一个表格块取满剩余高度，文本块不取满")]
    public void Only_the_last_table_tree_or_form_block_fills_the_region()
    {
        IPageBlock[] blocks =
        [
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]),
            new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])),
            new PageEntryBlock([PageEntry.Plain("乙", Tone.Normal)]),
        ];

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(blocks);

        Assert.Equal(3, plan.Count);
        Assert.False(plan[0].Fills);
        Assert.True(plan[1].Fills);
        Assert.False(plan[2].Fills);
        Assert.True(plan[2].FromBottom);
    }

    [Fact(DisplayName = "取满高度块之后的块自区域底部起算")]
    public void Blocks_after_the_filling_block_are_measured_from_the_bottom()
    {
        IPageBlock[] blocks =
        [
            Text("一"),
            new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])),
            new PageFieldBlock([new PageField("标签", "取值", Tone.Normal), new PageField("另一", "取值", Tone.Normal)]),
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]),
        ];

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(blocks);

        Assert.False(plan[0].Fills);
        Assert.True(plan[1].Fills);
        Assert.True(plan[2].FromBottom);
        Assert.Equal(2, plan[2].Bottom);
        Assert.True(plan[3].FromBottom);
        Assert.Equal(0, plan[3].Bottom);
    }

    [Fact(DisplayName = "只有条目块时都不取满高度，块之间留一行间隔")]
    public void Entry_only_regions_keep_their_row_count_with_a_gap()
    {
        IPageBlock[] blocks =
        [
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal), PageEntry.Plain("乙", Tone.Normal)]),
            new PageEntryBlock([PageEntry.Plain("丙", Tone.Normal)]),
        ];

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(blocks);

        Assert.DoesNotContain(plan, slot => slot.Fills);
        Assert.DoesNotContain(plan, slot => slot.FromBottom);
        Assert.Equal(0, plan[0].Top);
        Assert.Equal(3, plan[1].Top);
        Assert.Equal(4, PageRegionLayout.RowsOf(blocks));
    }

    [Fact(DisplayName = "单独的表格块取最小可读行数，文本块按内容行数")]
    public void A_lone_filling_block_takes_the_minimum_readable_rows()
    {
        IPageBlock[] blocks = [Text("一", "二")];

        Assert.Equal(2, PageRegionLayout.RowsOf(blocks));
        Assert.Equal(
            PageRegionLayout.MinimumFillRows,
            PageRegionLayout.RowsOf([new PageTableBlock(new PageTable(["列"], []))]));
    }

    [Fact(DisplayName = "固定块与取满高度块同区时取满高度块保留最小可读行数")]
    public void A_filling_block_keeps_its_minimum_next_to_fixed_blocks()
    {
        IPageBlock fields = new PageFieldBlock(
        [
            new PageField("标签", "取值", Tone.Normal),
            new PageField("另一", "取值", Tone.Normal),
        ]);
        IPageBlock table = new PageTableBlock(new PageTable(["列"], []));

        Assert.Equal(2 + PageRegionLayout.MinimumFillRows + 1, PageRegionLayout.RowsOf([fields, table]));
        Assert.Equal(
            2 + PageRegionLayout.MinimumFillRows + 1 + PageLabels.FrameRows,
            PageRegionLayout.DetailRowsOf(40, [fields, table]));
        Assert.Equal(2 + PageRegionLayout.MinimumFillRows + 1, PageRegionLayout.RowsOf([table, fields]));
    }

    [Fact(DisplayName = "详情区为空时没有块，行数为零且不占位")]
    public void An_empty_detail_region_takes_no_rows()
    {
        Assert.Empty(PageRegionLayout.Plan([]));
        Assert.Equal(0, PageRegionLayout.RowsOf([]));
        Assert.Equal(0, PageRegionLayout.DetailRowsOf(30, []));
        Assert.False(PageRegionLayout.HasEntries([]));
        Assert.False(PageRegionLayout.HasActionable([]));
        Assert.False(PageRegionLayout.HasFocusable([]));
    }

    [Fact(DisplayName = "详情区高度为内容行数加边框，未触及上限时如实取用")]
    public void Detail_rows_follow_the_content_until_the_cap()
    {
        IPageBlock fields = new PageFieldBlock(
        [
            new PageField("标签", "取值", Tone.Normal),
            new PageField("另一", "取值", Tone.Normal),
        ]);

        Assert.Equal(2 + PageLabels.FrameRows, PageRegionLayout.DetailRowsOf(40, [fields]));
        // 文本块按内容行数取高，不保留取满高度的最小行数
        Assert.Equal(1 + PageLabels.FrameRows, PageRegionLayout.DetailRowsOf(40, [Text("一")]));
    }

    [Fact(DisplayName = "详情区内容再多也不超过可用高度的固定比例")]
    public void Detail_rows_stop_at_the_share_of_the_available_height()
    {
        IPageBlock many = new PageFieldBlock(
            [.. Enumerable.Range(0, 40).Select(index => new PageField($"标签 {index}", "取值", Tone.Normal))]);

        int rows = PageRegionLayout.DetailRowsOf(50, [many]);

        Assert.Equal(50 * PageRegionLayout.DetailShare / PageRegionLayout.DetailShareBase, rows);
        Assert.True(rows < 40 + PageLabels.FrameRows);
    }

    [Fact(DisplayName = "可用高度不足时详情区收起，为主内容留出保底可读行数")]
    public void Detail_rows_collapse_when_the_height_is_tight()
    {
        IPageBlock fields = new PageFieldBlock(
            [.. Enumerable.Range(0, 20).Select(index => new PageField($"标签 {index}", "取值", Tone.Normal))]);

        Assert.Equal(0, PageRegionLayout.DetailRowsOf(0, [fields]));
        Assert.Equal(0, PageRegionLayout.DetailRowsOf(PageRegionLayout.MinimumMainRows, [fields]));
        Assert.Equal(
            PageLabels.FrameRows + 1,
            PageRegionLayout.DetailRowsOf(PageRegionLayout.MinimumMainRows + PageLabels.FrameRows + 1, [fields]));
        foreach (int available in new[] { 12, 20, 30, 50 })
        {
            int rows = PageRegionLayout.DetailRowsOf(available, [fields]);

            Assert.True(available - rows >= PageRegionLayout.MinimumMainRows);
        }
    }

    [Fact(DisplayName = "清单条目、表格行与树节点携带动作时该区域可操作")]
    public void Actions_count_on_entries_rows_and_nodes()
    {
        PageRowAction open = PageRowAction.Open(new PageDescriptor("目标", "目标", []));

        Assert.True(PageRegionLayout.HasActionable([new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal) with { Action = open }])]));
        Assert.True(PageRegionLayout.HasActionable(
            [new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"], open)]))]));
        Assert.True(PageRegionLayout.HasActionable(
            [new PageTreeBlock(new PageTree([new PageTreeNode("根", [], open)]))]));
        Assert.False(PageRegionLayout.HasActionable([Text("一")]));
    }

    [Fact(DisplayName = "字段块与清单条目块可聚焦，文本、表格与树块不交条目视图")]
    public void Fields_and_entries_are_focusable()
    {
        Assert.True(PageRegionLayout.HasEntries([new PageFieldBlock([])]));
        Assert.True(PageRegionLayout.HasEntries([new PageEntryBlock([])]));
        Assert.False(PageRegionLayout.HasEntries([Text("一")]));
        Assert.False(PageRegionLayout.HasEntries([new PageTreeBlock(new PageTree([]))]));
        Assert.False(PageRegionLayout.HasEntries([new PageTableBlock(new PageTable([], []))]));
    }

    [Fact(DisplayName = "表格、树、条目与表单可聚焦，文本按可聚焦标记判断")]
    public void Focusable_blocks_follow_their_view_capability()
    {
        Assert.True(PageRegionLayout.HasFocusable([new PageFieldBlock([])]));
        Assert.True(PageRegionLayout.HasFocusable([new PageEntryBlock([])]));
        Assert.True(PageRegionLayout.HasFocusable([new PageTableBlock(new PageTable([], []))]));
        Assert.True(PageRegionLayout.HasFocusable([new PageTreeBlock(new PageTree([]))]));
        Assert.True(PageRegionLayout.HasFocusable([Text("一")]));
        Assert.False(PageRegionLayout.HasFocusable([]));
    }

    [Fact(DisplayName = "表单块与表格、树一样取满剩余高度，并算作可聚焦区域")]
    public void Form_blocks_fill_and_are_focusable()
    {
        IPageBlock form = new PageFormBlock(new PageForm(
            "key",
            "标题",
            [new FormField("字段")],
            PageCommand.SubmitDraft,
            "提示"));

        PageRegionSlot slot = Assert.Single(PageRegionLayout.Plan([form]));

        Assert.True(slot.Fills);
        Assert.Equal(PageBlockKind.Form, slot.Kind);
        Assert.True(PageRegionLayout.HasEntries([form]));
    }

    [Fact(DisplayName = "随正文滚动的表格块不取满高度，按标题、表头与数据行计高")]
    public void A_scrolling_table_keeps_its_row_count()
    {
        PageTableBlock table = new(new PageTable(["列"], [new PageTableRow(["值"])]))
        {
            Title = "分区",
            ScrollsWithRegion = true,
        };

        PageRegionSlot slot = Assert.Single(PageRegionLayout.Plan([table]));

        Assert.False(slot.Fills);
        Assert.Equal(3, PageRegionLayout.RowsOf([table]));
    }

    [Fact(DisplayName = "只读树按内容行数取高，带动作的树取满剩余高度")]
    public void A_read_only_tree_keeps_its_row_count()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageTreeBlock readOnly = new(new PageTree(
            [new PageTreeNode("根", [new PageTreeNode("子", [])])]));
        PageTreeBlock actionable = new(new PageTree(
            [new PageTreeNode("根", [new PageTreeNode("子", [], action)], action)]));

        PageRegionSlot readOnlySlot = Assert.Single(PageRegionLayout.Plan([readOnly]));
        PageRegionSlot actionableSlot = Assert.Single(PageRegionLayout.Plan([actionable]));

        Assert.False(readOnlySlot.Fills);
        Assert.Equal(2, PageRegionLayout.RowsOf([readOnly]));
        Assert.True(actionableSlot.Fills);
    }

    private static PageTextBlock Text(params string[] lines) =>
        new([.. lines.Select(line => new ContentLine(line, Tone.Normal))]);
}
