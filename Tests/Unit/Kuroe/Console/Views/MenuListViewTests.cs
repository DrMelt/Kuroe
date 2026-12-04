using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>菜单滚动窗口：当前项始终落在可见区内，窗口不越过首尾。</summary>
public sealed class MenuListViewTests
{
    [Fact(DisplayName = "菜单项不超过可见行时从首项画起")]
    public void Short_menus_start_at_the_first_item()
    {
        Assert.Equal(0, MenuListView<string>.FirstVisible(5, 5, 5));
        Assert.Equal(0, MenuListView<string>.FirstVisible(0, 3, 10));
    }

    [Fact(DisplayName = "当前项移到可见区外时窗口跟随")]
    public void The_window_follows_the_current_item()
    {
        Assert.Equal(0, MenuListView<string>.FirstVisible(0, 30, 10));
        Assert.Equal(0, MenuListView<string>.FirstVisible(8, 30, 10));
        Assert.Equal(1, MenuListView<string>.FirstVisible(10, 30, 10));
        Assert.Equal(20, MenuListView<string>.FirstVisible(29, 30, 10));
    }

    [Fact(DisplayName = "没有可见行时窗口从首项画起")]
    public void Zero_rows_start_at_the_first_item()
    {
        Assert.Equal(0, MenuListView<string>.FirstVisible(5, 10, 0));
    }
}