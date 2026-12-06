using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>区域落位：取满高度块之后的块自区域底部起算，末块贴底，不与取满高度块重叠。</summary>
public sealed class PageRegionHostTests
{
    [Fact(DisplayName = "取满高度块之后的最后一块贴在区域底部")]
    public void The_last_block_after_the_filling_block_sits_at_the_bottom()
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
        Assert.Equal(3, hosts.Length);
        Assert.Equal(10, hosts[0].Frame.Height);
        Assert.Equal(7, hosts[1].Frame.Y);
        Assert.Equal(9, hosts[2].Frame.Y);
    }

    [Fact(DisplayName = "没有取满高度块时各块自区域顶部依次排列")]
    public void Blocks_without_a_filling_block_start_at_the_top()
    {
        PageRegionHost region = new() { Width = 20, Height = 10 };
        region.Show(
        [
            new PageEntryBlock(
            [
                PageEntry.Plain("甲", Tone.Normal),
                PageEntry.Plain("乙", Tone.Normal),
            ]),
            new PageFieldBlock([new PageField("标签", "取值", Tone.Normal)]),
        ]);

        region.Layout();

        PageBodyHost[] hosts = [.. region.SubViews.OfType<PageBodyHost>()];
        Assert.Equal(2, hosts.Length);
        Assert.Equal(0, hosts[0].Frame.Y);
        Assert.Equal(2, hosts[0].Frame.Height);
        Assert.Equal(2, hosts[1].Frame.Y);
        Assert.Equal(1, hosts[1].Frame.Height);
    }
}
