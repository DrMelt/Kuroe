using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>可滚动的色调文本视图：偏移按内容与视口高度钳制，方向键、翻页键与首尾键移动视口。</summary>
public sealed class ToneLinesViewTests
{
    [Fact(DisplayName = "滚动偏移不越过内容首尾，内容收缩后回到可滚动范围")]
    public void Offset_stays_within_the_content()
    {
        ToneLinesView view = Scrollable();
        view.Show(Lines(20));
        Assert.Equal(20, view.ContentRows);

        view.ScrollTo(5);
        Assert.Equal(5, view.Offset);

        view.ScrollTo(100);
        Assert.Equal(15, view.Offset);

        view.ScrollBy(-100);
        Assert.Equal(0, view.Offset);

        view.ScrollTo(100);
        view.Show(Lines(5));
        Assert.Equal(0, view.Offset);
    }

    [Fact(DisplayName = "方向键、翻页键与首尾键移动视口")]
    public void Keys_move_the_viewport()
    {
        ToneLinesView view = Scrollable();
        view.Show(Lines(20));

        view.NewKeyDownEvent(Key.CursorDown);
        Assert.Equal(1, view.Offset);

        view.NewKeyDownEvent(Key.PageDown);
        Assert.Equal(5, view.Offset);

        view.NewKeyDownEvent(Key.End);
        Assert.Equal(15, view.Offset);

        view.NewKeyDownEvent(Key.Home);
        Assert.Equal(0, view.Offset);
    }

    [Fact(DisplayName = "固定文本区不接受焦点")]
    public void A_fixed_text_view_does_not_accept_focus()
    {
        ToneLinesView view = new();

        Assert.False(view.CanFocus);
    }

    private static ToneLinesView Scrollable()
    {
        ToneLinesView view = new(scrollable: true)
        {
            Width = 20,
            Height = 5,
        };
        view.Layout(new System.Drawing.Size(20, 5));

        return view;
    }

    private static IReadOnlyList<ContentLine> Lines(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new ContentLine($"行 {index}", Tone.Normal))];
}