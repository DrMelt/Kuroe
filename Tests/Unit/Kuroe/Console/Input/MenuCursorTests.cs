using Kuroe.Console.Input;
using Xunit;

namespace Kuroe.Console.Tests.Input;

/// <summary>菜单光标判定：方向键、翻页、首末、选定与取消。</summary>
public sealed class MenuCursorTests
{
    [Fact(DisplayName = "方向键逐项移动且不越界")]
    public void Arrow_keys_move_one_item_without_leaving_the_range()
    {
        MenuCursor cursor = new(3);

        Assert.False(cursor.Move(MenuKey.Up));
        Assert.True(cursor.Move(MenuKey.Down));
        Assert.Equal(1, cursor.Index);
        Assert.True(cursor.Move(MenuKey.Down));
        Assert.Equal(2, cursor.Index);
        Assert.False(cursor.Move(MenuKey.Down));
        Assert.Equal(2, cursor.Index);
    }

    [Fact(DisplayName = "翻页按页长移动并在两端停住")]
    public void Page_keys_move_by_one_page()
    {
        MenuCursor cursor = new(MenuCursor.PageSize * 3);

        cursor.Move(MenuKey.PageDown);

        Assert.Equal(MenuCursor.PageSize, cursor.Index);

        cursor.Move(MenuKey.PageUp);

        Assert.Equal(0, cursor.Index);

        cursor.Move(MenuKey.End);
        cursor.Move(MenuKey.PageDown);

        Assert.Equal(MenuCursor.PageSize * 3 - 1, cursor.Index);
    }

    [Fact(DisplayName = "翻页按给定页长移动")]
    public void Page_keys_use_the_given_page_size()
    {
        MenuCursor cursor = new(10);

        cursor.Move(MenuKey.PageDown, 3);

        Assert.Equal(3, cursor.Index);

        cursor.Move(MenuKey.PageUp, 2);

        Assert.Equal(1, cursor.Index);
    }

    [Fact(DisplayName = "首末键移到两端")]
    public void Home_and_end_jump_to_the_edges()
    {
        MenuCursor cursor = new(5);

        cursor.Move(MenuKey.End);

        Assert.Equal(4, cursor.Index);

        cursor.Move(MenuKey.Home);

        Assert.Equal(0, cursor.Index);
    }

    [Fact(DisplayName = "没有选项时移动不生效")]
    public void Empty_menu_ignores_every_key()
    {
        MenuCursor cursor = new(0);

        Assert.True(cursor.IsEmpty);
        Assert.False(cursor.Move(MenuKey.Down));
        Assert.Equal(0, cursor.Index);
    }

    [Fact(DisplayName = "选中给取值，取消给取消项")]
    public void Picking_returns_the_choice_and_escape_returns_the_cancel_value()
    {
        MenuChoice<string> picked = MenuChoice<string>.Picked("选中项");
        MenuChoice<string> canceled = MenuChoice<string>.Escape("取消项");

        Assert.Equal("选中项", picked.Value);
        Assert.False(picked.Canceled);
        Assert.Equal("取消项", canceled.Value);
        Assert.True(canceled.Canceled);
    }
}