using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>焦点与选中保持：页可用初始焦点覆盖，未覆盖时按主内容、详情区与上下文操作的次序退让，
/// 退让链末位即上下文操作，因而只由前两区决定；操作列表按文案复原，正文滚动位置按内容行数保持或钳制。
/// 判定都不依赖界面库。</summary>
public sealed class PageFocusPolicyTests
{
    [Fact(DisplayName = "主内容有可操作条目时焦点在主内容")]
    public void Main_wins_when_it_has_actions()
    {
        Assert.Equal(PageFocus.Main, PageFocusPolicy.Default(main: true, detail: true));
        Assert.Equal(PageFocus.Main, PageFocusPolicy.Of(null, true, true));
    }

    [Fact(DisplayName = "主内容不可聚焦时退到详情区字段，再到上下文操作")]
    public void Detail_then_operations()
    {
        Assert.Equal(PageFocus.Detail, PageFocusPolicy.Default(main: false, detail: true));
        Assert.Equal(PageFocus.Operations, PageFocusPolicy.Default(main: false, detail: false));
        Assert.Equal(PageFocus.Operations, PageFocusPolicy.Of(null, false, false));
    }

    [Fact(DisplayName = "页给出的初始焦点覆盖默认判定")]
    public void The_page_can_override_the_default()
    {
        Assert.Equal(PageFocus.Detail, PageFocusPolicy.Of(PageFocus.Detail, true, true));
        Assert.Equal(PageFocus.Operations, PageFocusPolicy.Of(PageFocus.Operations, true, true));
        Assert.Equal(PageFocus.Main, PageFocusPolicy.Of(PageFocus.Main, false, false));
    }

    [Fact(DisplayName = "操作列表按文案复原选中项，文案不在时回到首项")]
    public void Operations_restore_by_label()
    {
        Assert.Equal(1, PageSelection.Restore([PageNames.Refresh, PageNames.Root], PageNames.Root));
        Assert.Equal(0, PageSelection.Restore([PageNames.Refresh, PageNames.Root], PageNames.Exit));
        Assert.Equal(0, PageSelection.Restore([PageNames.Refresh], null));
        Assert.Equal(-1, PageSelection.Restore([], PageNames.Refresh));
    }

    [Fact(DisplayName = "选中跳过只读条目，全只读时没有选中项")]
    public void Selection_skips_read_only_entries()
    {
        PageEntry plain = PageEntry.Plain("只读", Tone.Normal);
        PageEntry first = PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", []));
        PageEntry second = PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", []));
        PageEntry[] entries = [plain, first, plain, second, plain];

        Assert.Equal(1, PageSelection.FirstActionable(entries));
        Assert.Equal(3, PageSelection.LastActionable(entries));
        Assert.Equal(1, PageSelection.Next(entries, -1));
        Assert.Equal(3, PageSelection.Next(entries, 1));
        Assert.Equal(-1, PageSelection.Next(entries, 3));
        Assert.Equal(1, PageSelection.Previous(entries, 3));
        Assert.Equal(-1, PageSelection.Previous(entries, 1));
        Assert.Equal(1, PageSelection.Restore(entries, null, -1));
        Assert.Equal(3, PageSelection.Restore(entries, null, 2));
        Assert.Equal(1, PageSelection.Restore(entries, "只读", -1));
        Assert.Equal(-1, PageSelection.Restore([plain], null, 0));
        Assert.Equal(-1, PageSelection.Restore([], null, -1));
    }

    [Fact(DisplayName = "内容行数不减少时保持滚动位置，减少时钳制到末页")]
    public void Scrolling_keeps_the_position_or_clamps_to_the_last_page()
    {
        Assert.Equal(4, PageSelection.Scroll(4, 20, 10));
        Assert.Equal(5, PageSelection.Scroll(9, 15, 10));
        Assert.Equal(0, PageSelection.Scroll(9, 3, 10));
    }
}