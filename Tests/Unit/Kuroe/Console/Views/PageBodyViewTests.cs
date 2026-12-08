using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>页面正文的条目交互：方向键移动当前条目，Enter 只在条目动作存在时请求动作，只读条目不触发；
/// 带稳定标识的条目刷新后按标识复原选中项。</summary>
public sealed class PageBodyViewTests
{
    [Fact(DisplayName = "方向键移动当前条目，Enter 请求条目动作")]
    public void Enter_activates_the_selected_action_entry()
    {
        PageBodyView body = new();
        PageEntry first = PageEntry.Open(
            "任务一",
            Tone.Normal,
            new PageDescriptor("task:1", "任务一", []));
        PageEntry second = PageEntry.Open(
            "任务二",
            Tone.Normal,
            new PageDescriptor("task:2", "任务二", []));
        body.Show([PageEntry.Plain("标题", Tone.Section), first, second]);
        PageRowAction? activated = null;
        body.ActionInvoked += action => activated = action;

        Assert.Equal(1, body.SelectedIndex);
        Assert.True(body.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal(2, body.SelectedIndex);
        Assert.True(body.NewKeyDownEvent(Key.Enter));

        Assert.Equal(second.Action, activated);
    }

    [Fact(DisplayName = "只读条目按 Enter 不请求动作，按键交给区域")]
    public void Enter_on_a_read_only_entry_does_nothing()
    {
        PageBodyView body = new();
        body.Show([PageEntry.Plain("标题", Tone.Section)]);
        PageRowAction? activated = null;
        body.ActionInvoked += action => activated = action;

        Assert.False(body.NewKeyDownEvent(Key.Enter));

        Assert.Null(activated);
    }

    [Fact(DisplayName = "带稳定标识的条目按标识复原选中项")]
    public void Stable_keys_restore_the_selection()
    {
        PageBodyView body = new();
        body.Show(
        [
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
            PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", [])),
            PageEntry.Open("丙", Tone.Normal, new PageDescriptor("c", "丙", [])),
        ]);
        Assert.True(body.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal(1, body.SelectedIndex);

        body.Show(
        [
            PageEntry.Open("丙", Tone.Normal, new PageDescriptor("c", "丙", [])),
            PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", [])),
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
        ]);

        Assert.Equal(1, body.SelectedIndex);
        Assert.Equal("b", body.SelectedEntry?.Key);
    }

    [Fact(DisplayName = "块标题作为首行画出，不参与选中")]
    public void The_block_title_sits_above_the_entries()
    {
        PageBodyView body = new();
        PageEntry first = PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", []));

        body.Show([first, PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", []))], "待处理 2 项");

        // 标题不占条目序号，首项仍可被 Enter 激活
        Assert.Equal(0, body.SelectedIndex);
        Assert.Equal(first, body.SelectedEntry);
    }

    [Fact(DisplayName = "选中行变化时给出包含块标题的内容行号")]
    public void Selection_moves_report_the_content_row()
    {
        PageBodyView body = new();
        body.Show(
        [
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
            PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", [])),
        ],
            "区块");
        int? moved = null;
        body.SelectionMoved += row => moved = row;

        Assert.True(body.NewKeyDownEvent(Key.CursorDown));

        Assert.Equal(2, moved);
        Assert.Equal(2, body.SelectedContentRow);
    }

    [Fact(DisplayName = "条目已到首尾时方向键交给区域滚动")]
    public void A_key_at_the_entry_boundary_is_left_to_the_region()
    {
        PageBodyView body = new();
        body.Show(
        [
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
            PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", [])),
        ]);

        Assert.True(body.NewKeyDownEvent(Key.CursorDown));
        Assert.False(body.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal(1, body.SelectedIndex);
    }

    [Fact(DisplayName = "翻页键与首尾键交给区域")]
    public void Page_keys_are_left_to_the_region()
    {
        PageBodyView body = new();
        body.Show([PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", []))]);

        Assert.False(body.NewKeyDownEvent(Key.PageUp));
        Assert.False(body.NewKeyDownEvent(Key.PageDown));
        Assert.False(body.NewKeyDownEvent(Key.Home));
        Assert.False(body.NewKeyDownEvent(Key.End));
    }

    [Fact(DisplayName = "鼠标滚轮交给区域")]
    public void Mouse_wheel_is_left_to_the_region()
    {
        PageBodyView body = new();
        body.Show([PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", []))]);
        List<int> requested = [];
        body.ScrollRequested += requested.Add;

        body.NewMouseEvent(Wheel(MouseFlags.WheeledDown));
        body.NewMouseEvent(Wheel(MouseFlags.WheeledUp));

        Assert.Equal([3, -3], requested);
    }

    [Fact(DisplayName = "方向键跳过只读条目，选中只落在带动作的条目上")]
    public void Direction_keys_skip_read_only_entries()
    {
        PageBodyView body = new();
        PageEntry first = PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", []));
        PageEntry second = PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", []));
        body.Show(
        [
            PageEntry.Plain("说明", Tone.Hint),
            first,
            PageEntry.Plain("分隔", Tone.Hint),
            second,
        ]);

        Assert.Equal(1, body.SelectedIndex);
        Assert.True(body.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal(3, body.SelectedIndex);
        Assert.False(body.NewKeyDownEvent(Key.CursorDown));
        Assert.True(body.NewKeyDownEvent(Key.CursorUp));
        Assert.Equal(1, body.SelectedIndex);
    }

    [Fact(DisplayName = "全只读条目没有选中项，方向键与 Enter 交给区域")]
    public void A_block_without_actions_has_no_selection()
    {
        PageBodyView body = new();
        body.Show(
        [
            PageEntry.Plain("甲", Tone.Normal),
            PageEntry.Plain("乙", Tone.Hint),
        ]);

        Assert.Equal(-1, body.SelectedIndex);
        Assert.False(body.NewKeyDownEvent(Key.CursorDown));
        Assert.False(body.NewKeyDownEvent(Key.Enter));
        Assert.Equal(-1, body.SelectedIndex);
    }

    [Fact(DisplayName = "点击只读条目不改变当前选中")]
    public void Clicking_a_read_only_entry_keeps_the_selection()
    {
        PageBodyView body = new();
        body.Show(
        [
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
            PageEntry.Plain("说明", Tone.Hint),
        ]);
        Assert.Equal(0, body.SelectedIndex);

        body.NewMouseEvent(Click(1));

        Assert.Equal(0, body.SelectedIndex);
    }

    [Fact(DisplayName = "没有稳定标识时按原序号就近取可选条目")]
    public void Without_keys_the_index_is_clamped()
    {
        PageBodyView body = new();
        body.Show(
        [
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
            PageEntry.Open("乙", Tone.Normal, new PageDescriptor("b", "乙", [])),
        ]);
        Assert.True(body.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal(1, body.SelectedIndex);

        body.Show([PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", []))]);

        Assert.Equal(0, body.SelectedIndex);
    }

    private static Mouse Click(int y) =>
        new()
        {
            Flags = MouseFlags.LeftButtonClicked,
            Position = new System.Drawing.Point(0, y),
        };

    private static Mouse Wheel(MouseFlags flags) =>
        new()
        {
            Flags = flags,
            Position = new System.Drawing.Point(0, 0),
        };
}