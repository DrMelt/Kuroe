using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>区域落位与整体滚动：块之间留一行间隔，没有表格、树或表单时区域按内容总高滚动，
/// 表格、树与表单独占区域时保留自身视口；进入新页可回到开头，刷新同一页保留偏移并跟随末尾。</summary>
public sealed class PageRegionHostTests
{
    [Fact(DisplayName = "没有取满高度块时各块按内容高度排列并留出一行间隔")]
    public void Blocks_stack_at_their_content_height_with_a_gap()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageTextBlock([new ContentLine("一", Tone.Normal)]),
            new PageFieldBlock(
            [
                new PageField("标签", "取值", Tone.Normal),
                new PageField("另一", "取值", Tone.Normal),
            ]),
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]),
        ]);

        region.Layout();

        PageBodyHost[] hosts = [.. region.SubViews.OfType<PageBodyHost>()];
        Assert.True(region.ScrollsContent);
        Assert.Equal(6, region.ContentRows);
        Assert.Equal(0, hosts[0].Frame.Y);
        Assert.Equal(1, hosts[0].Frame.Height);
        Assert.Equal(2, hosts[1].Frame.Y);
        Assert.Equal(2, hosts[1].Frame.Height);
        Assert.Equal(5, hosts[2].Frame.Y);
        Assert.Equal(1, hosts[2].Frame.Height);
    }

    [Fact(DisplayName = "表格块占满区域时由表格自身滚动，区域不再整体滚动")]
    public void A_filling_block_keeps_the_region_fixed()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show([new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])]))]);

        region.Layout();

        PageBodyHost host = Assert.IsType<PageBodyHost>(Assert.Single(region.SubViews));
        Assert.False(region.ScrollsContent);
        Assert.Equal(0, host.Frame.Y);
        Assert.Equal(10, host.Frame.Height);
        Assert.Equal(10, region.ContentRows);
    }

    [Fact(DisplayName = "随正文滚动的表格块按内容高度排布，区域整体滚动")]
    public void A_scrolling_table_leaves_the_region_scrollable()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])]))
            {
                Title = "分区",
                ScrollsWithRegion = true,
            },
            new PageTextBlock([new ContentLine("后续", Tone.Normal)]),
        ]);

        region.Layout();

        PageBodyHost[] hosts = [.. region.SubViews.OfType<PageBodyHost>()];
        Assert.True(region.ScrollsContent);
        Assert.Equal(5, region.ContentRows);
        Assert.Equal(3, hosts[0].Frame.Height);
        Assert.Equal(4, hosts[1].Frame.Y);
    }

    [Fact(DisplayName = "区域按内容总高滚动，偏移不越过首尾")]
    public void The_region_scrolls_the_whole_content()
    {
        PageRegionHost region = new() { Width = 20, Height = 5 };
        region.Show(
        [
            new PageEntryBlock(
                [.. Enumerable.Range(0, 10).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        region.Layout(new System.Drawing.Size(20, 5));

        Assert.True(region.ScrollsContent);
        Assert.Equal(10, region.ContentRows);

        region.ScrollTo(3);
        Assert.Equal(3, region.Offset);

        region.ScrollBy(100);
        Assert.Equal(5, region.Offset);

        region.ScrollBy(-100);
        Assert.Equal(0, region.Offset);

        region.EnsureVisible(9);
        Assert.Equal(5, region.Offset);

        region.SetFocus();
        Assert.True(region.NewKeyDownEvent(Key.Home));
        Assert.Equal(0, region.Offset);
        Assert.True(region.NewKeyDownEvent(Key.PageDown));
        Assert.True(region.Offset > 0);
    }

    [Fact(DisplayName = "刷新同一页时位于末尾则跟到新的末尾")]
    public void The_region_follows_the_tail_when_it_was_at_the_end()
    {
        PageRegionHost region = new() { Width = 20, Height = 5 };
        region.Show(
        [
            new PageEntryBlock(
                [.. Enumerable.Range(0, 10).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        region.Layout(new System.Drawing.Size(20, 5));
        region.ScrollTo(5);

        region.Show(
        [
            new PageEntryBlock(
                [.. Enumerable.Range(0, 20).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);

        Assert.Equal(15, region.Offset);
    }

    [Fact(DisplayName = "进入新页回到开头，刷新同一页保留滚动位置")]
    public void A_new_page_resets_the_offset()
    {
        PageRegionHost region = new() { Width = 20, Height = 5 };
        region.Show(
        [
            new PageEntryBlock(
                [.. Enumerable.Range(0, 10).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        region.Layout(new System.Drawing.Size(20, 5));
        region.ScrollTo(4);

        region.Show(
        [
            new PageEntryBlock(
                [.. Enumerable.Range(0, 20).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        Assert.Equal(4, region.Offset);

        region.Show(
        [
            new PageEntryBlock(
                [.. Enumerable.Range(0, 20).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ],
        resetScroll: true);
        Assert.Equal(0, region.Offset);
    }
}
