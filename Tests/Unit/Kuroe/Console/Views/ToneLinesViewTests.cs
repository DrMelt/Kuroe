using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>固定的色调文本视图：按内容行数取高，不接受焦点，鼠标滚轮交给所在区域。</summary>
public sealed class ToneLinesViewTests
{
    [Fact(DisplayName = "内容行数按给出的行给出")]
    public void Content_rows_follow_the_lines()
    {
        ToneLinesView view = new();

        view.Show(Lines(20));

        Assert.Equal(20, view.ContentRows);
    }

    [Fact(DisplayName = "鼠标滚轮交给区域")]
    public void Mouse_wheel_is_left_to_the_region()
    {
        ToneLinesView view = new();
        view.Show(Lines(20));
        List<int> requested = [];
        view.ScrollRequested += requested.Add;

        view.NewMouseEvent(Wheel(MouseFlags.WheeledDown));
        view.NewMouseEvent(Wheel(MouseFlags.WheeledUp));

        Assert.Equal([3, -3], requested);
    }

    [Fact(DisplayName = "固定文本区不接受焦点")]
    public void A_fixed_text_view_does_not_accept_focus()
    {
        ToneLinesView view = new();

        Assert.False(view.CanFocus);
    }

    private static Mouse Wheel(MouseFlags flags) =>
        new()
        {
            Flags = flags,
            Position = new System.Drawing.Point(0, 0),
        };

    private static IReadOnlyList<ContentLine> Lines(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new ContentLine($"行 {index}", Tone.Normal))];
}