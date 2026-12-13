using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>区域落位与滚动：段之间留一行间隔。保留自身视口的表格、时间线与表单取满剩余高度，
/// 后续段自底部起算；没有保留视口的段时由区域整体滚动，进入新页可回到开头，刷新同一页保留偏移并跟随末尾。</summary>
public sealed class PageRegionHostTests
{
    [Fact(DisplayName = "各段按内容高度排列并留出一行间隔")]
    public void Segments_stack_at_their_content_height_with_a_gap()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageSegment.Text([PageLine.Plain("一")]),
            new PageSegment.Fields(
            [
                new PageField("标签", "取值", Tone.Normal),
                new PageField("另一", "取值", Tone.Normal),
            ]),
            new PageSegment.Entries([PageEntry.Plain("甲", Tone.Normal)]),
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

    [Fact(DisplayName = "表格保留自身视口并取满剩余高度")]
    public void A_table_fills_the_region()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show([new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])]))]);

        region.Layout();

        PageBodyHost host = Assert.IsType<PageBodyHost>(Assert.Single(region.SubViews));
        Assert.False(region.ScrollsContent);
        Assert.Equal(0, host.Frame.Y);
        Assert.Equal(10, host.Frame.Height);
        Assert.Equal(10, region.ContentRows);
        Assert.Equal(0, region.Offset);
    }

    [Fact(DisplayName = "表格保留自身视口时后续段自区域底部起算")]
    public void A_titled_table_leaves_the_following_segment_at_the_bottom()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])]))
            {
                Title = "分区",
            },
            new PageSegment.Text([PageLine.Plain("后续")]),
        ]);

        region.Layout();

        PageBodyHost[] hosts = [.. region.SubViews.OfType<PageBodyHost>()];
        Assert.False(region.ScrollsContent);
        Assert.Equal(8, hosts[0].Frame.Height);
        Assert.Equal(9, hosts[1].Frame.Y);
        Assert.Equal(1, hosts[1].Frame.Height);
        Assert.Equal(10, region.ContentRows);
    }

    [Fact(DisplayName = "表格声明随正文滚动时按内容高度排布，区域整体滚动")]
    public void A_scrolling_table_keeps_the_region_scrollable()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])]))
            {
                ScrollsWithRegion = true,
            },
        ]);

        region.Layout();

        PageBodyHost host = Assert.IsType<PageBodyHost>(Assert.Single(region.SubViews));
        Assert.True(region.ScrollsContent);
        Assert.Equal(0, host.Frame.Y);
        Assert.Equal(4, host.Frame.Height);
        Assert.Equal(4, region.ContentRows);
    }

    [Fact(DisplayName = "时间线保留自身视口，正文区域不滚动")]
    public void A_timeline_keeps_its_own_viewport()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageSegment.Timeline(
                [new PageTimelineItem("一", "头部", "正文", Tone.Normal, Tone.Normal, Expanded: false)]),
        ]);

        region.Layout();

        PageBodyHost host = Assert.IsType<PageBodyHost>(Assert.Single(region.SubViews));
        Assert.False(region.ScrollsContent);
        Assert.Equal(0, host.Frame.Y);
        Assert.Equal(10, host.Frame.Height);
        Assert.IsType<ProcessTimelineView>(host.CurrentView);
    }

    [Fact(DisplayName = "只读树随正文滚动时不显示树自身滚动条")]
    public void A_read_only_tree_in_a_scrolling_region_hides_its_own_scrollbars()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show([new PageSegment.Tree(new PageTree([new PageTreeNode("根", [])]))]);

        region.Layout();

        PageBodyHost host = Assert.IsType<PageBodyHost>(Assert.Single(region.SubViews));
        PageTreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);
        Assert.True(region.ScrollsContent);
        Assert.False(tree.ViewportSettings.HasFlag(ViewportSettingsFlags.HasScrollBars));
    }

    [Fact(DisplayName = "表单页面把表单排在段之后并取满剩余高度")]
    public void A_form_page_puts_the_form_after_the_segments()
    {
        PageRegionHost region = new() { Width = 40, Height = 10 };
        region.Show(
            [new PageSegment.Text([PageLine.Plain("说明")])],
            new PageForm("key", "标题", [new FormField("字段")], PageCommand.SubmitDraft, "提示"));

        region.Layout(new System.Drawing.Size(40, 10));

        PageBodyHost[] hosts = [.. region.SubViews.OfType<PageBodyHost>()];
        Assert.Equal(2, hosts.Length);
        Assert.False(region.ScrollsContent);
        Assert.Equal(1, hosts[0].Frame.Height);
        Assert.Equal(2, hosts[1].Frame.Y);
        Assert.Equal(8, hosts[1].Frame.Height);
        Assert.NotNull(region.Form);
    }

    [Fact(DisplayName = "区域按内容总高滚动，偏移不越过首尾")]
    public void The_region_scrolls_the_whole_content()
    {
        PageRegionHost region = new() { Width = 20, Height = 5 };
        region.Show(
        [
            new PageSegment.Entries(
                [.. Enumerable.Range(0, 10).Select(index => PageEntry.Open(
                    $"条目 {index}",
                    Tone.Normal,
                    new PageDescriptor($"i{index}", $"条目 {index}", [])))]),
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
            new PageSegment.Entries(
                [.. Enumerable.Range(0, 10).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        region.Layout(new System.Drawing.Size(20, 5));
        region.ScrollTo(5);

        region.Show(
        [
            new PageSegment.Entries(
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
            new PageSegment.Entries(
                [.. Enumerable.Range(0, 10).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        region.Layout(new System.Drawing.Size(20, 5));
        region.ScrollTo(4);

        region.Show(
        [
            new PageSegment.Entries(
                [.. Enumerable.Range(0, 20).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ]);
        Assert.Equal(4, region.Offset);

        region.Show(
        [
            new PageSegment.Entries(
                [.. Enumerable.Range(0, 20).Select(index => PageEntry.Plain($"条目 {index}", Tone.Normal))]),
        ],
        resetScroll: true);
        Assert.Equal(0, region.Offset);
    }

    [Fact(DisplayName = "空区域不滚动")]
    public void An_empty_region_does_not_scroll()
    {
        PageRegionHost region = new() { Width = 20, Height = 5 };
        region.Show([]);

        region.ScrollBy(3);

        Assert.False(region.ScrollsContent);
        Assert.Equal(0, region.ContentRows);
        Assert.Equal(0, region.Offset);
    }
}