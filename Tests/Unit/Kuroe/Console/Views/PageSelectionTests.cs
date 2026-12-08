using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>选中保持：操作列表按文案复原，条目只落在带动作的项上。判定都不依赖界面库。</summary>
public sealed class PageSelectionTests
{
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
}