using System.Drawing;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>选择窗口按条目数给出可见行数，超过上限时只占上限行数并保留滚动；双击与回车都返回选中项。</summary>
public sealed class MenuDialogTests
{
    [Fact(DisplayName = "选择窗口按条目数取高，空列表保留一行，超过上限只占上限行数")]
    public void The_selection_dialog_shows_every_row_up_to_the_cap()
    {
        AssertVisibleRows(count: 0, expected: 1);
        AssertVisibleRows(count: 1, expected: 1);
        AssertVisibleRows(count: 4, expected: 4);
        AssertVisibleRows(count: 20, expected: 20);
        AssertVisibleRows(count: 21, expected: 20);
    }

    [Fact(DisplayName = "双击选择项返回选中项序号")]
    public void Double_click_returns_the_selected_item()
    {
        using TuiInteractionPort.MenuDialog dialog = new("选择", ["一", "二", "三"]);
        dialog.Layout(new Size(80, 30));
        ListView list = Assert.Single(dialog.SubViews.OfType<ListView>());

        list.NewMouseEvent(MouseAt(MouseFlags.LeftButtonClicked, row: 2));
        Assert.Equal(2, list.SelectedItem);

        list.NewMouseEvent(MouseAt(MouseFlags.LeftButtonDoubleClicked, row: 2));

        Assert.Equal(2, dialog.Result);
    }

    [Fact(DisplayName = "回车返回选中项序号")]
    public void Enter_returns_the_selected_item()
    {
        using TuiInteractionPort.MenuDialog dialog = new("选择", ["一", "二", "三"]);
        dialog.Layout(new Size(80, 30));
        ListView list = Assert.Single(dialog.SubViews.OfType<ListView>());
        list.SelectedItem = 2;

        Assert.True(list.NewKeyDownEvent(Key.Enter));

        Assert.Equal(2, dialog.Result);
    }

    private static void AssertVisibleRows(int count, int expected)
    {
        string[] labels = [.. Enumerable.Range(0, count).Select(index => $"项 {index}")];
        using TuiInteractionPort.MenuDialog dialog = new("选择", labels);

        dialog.Layout(new Size(80, 30));

        Assert.Equal(expected, dialog.Viewport.Height);
    }

    private static Mouse MouseAt(MouseFlags flags, int row) =>
        new()
        {
            Flags = flags,
            Position = new Point(0, row),
        };
}