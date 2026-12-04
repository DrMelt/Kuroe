using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>页面正文的行交互：方向键移动当前行，Enter 只在行动作存在时请求动作，只读行不触发。</summary>
public sealed class PageBodyViewTests
{
    [Fact(DisplayName = "方向键移动当前行，Enter 请求行动作")]
    public void Enter_activates_the_selected_action_row()
    {
        PageBodyView body = new();
        PageRow first = PageRow.Open(
            "任务一",
            Tone.Normal,
            new PageDescriptor("task:1", "任务一", []));
        PageRow second = PageRow.Open(
            "任务二",
            Tone.Normal,
            new PageDescriptor("task:2", "任务二", []));
        body.Show([PageRow.Plain("标题", Tone.Section), first, second]);
        PageRow? activated = null;
        body.RowActivated += row => activated = row;

        Assert.Equal(1, body.SelectedIndex);
        Assert.True(body.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal(2, body.SelectedIndex);
        Assert.True(body.NewKeyDownEvent(Key.Enter));

        Assert.Same(second, activated);
    }

    [Fact(DisplayName = "只读行按 Enter 不请求动作")]
    public void Enter_on_a_read_only_row_does_nothing()
    {
        PageBodyView body = new();
        body.Show([PageRow.Plain("标题", Tone.Section)]);
        PageRow? activated = null;
        body.RowActivated += row => activated = row;

        Assert.True(body.NewKeyDownEvent(Key.Enter));

        Assert.Null(activated);
    }
}