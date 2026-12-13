using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>过程时间线：折叠项只占头部，展开项按宽度完整换行；选择只落在头部，
/// 同一段标识刷新保留展开与选中，切换页面重置。</summary>
public sealed class ProcessTimelineViewTests
{
    [Fact(DisplayName = "折叠项只显示头部，展开后完整换行且不截断")]
    public void Expanding_shows_the_full_body_without_truncation()
    {
        ProcessTimelineView view = Timeline();
        string longText = new('长', 120);

        view.Show(Segment("test", longText));

        Assert.Equal(2, view.ContentRows);
        Assert.Equal("a", view.SelectedKey);
        Assert.True(view.NewKeyDownEvent(Key.CursorDown));
        Assert.Equal("b", view.SelectedKey);
        Assert.True(view.NewKeyDownEvent(Key.Enter));
        Assert.True(view.IsExpanded("b"));
        Assert.True(view.ContentRows > 2);

        string body = string.Concat(Enumerable.Range(2, view.ContentRows - 2).Select(view.TextAt))
            .Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains(longText, body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "同一段标识刷新保留展开与选中，切换段标识重置")]
    public void Expansion_and_selection_survive_a_refresh_of_the_same_segment()
    {
        ProcessTimelineView view = Timeline();
        view.Show(Segment("test", "正文"));
        view.NewKeyDownEvent(Key.CursorDown);
        view.NewKeyDownEvent(Key.Enter);

        view.Show(Segment("test", "正文更新"));

        Assert.True(view.IsExpanded("b"));
        Assert.Equal("b", view.SelectedKey);

        view.Show(Segment("other", "正文更新"));

        Assert.False(view.IsExpanded("b"));
        Assert.Equal("a", view.SelectedKey);
    }

    [Fact(DisplayName = "左右键展开与折叠当前项")]
    public void Left_and_right_keys_toggle_the_selected_item()
    {
        ProcessTimelineView view = Timeline();
        view.Show(Segment("test", "正文"));
        view.NewKeyDownEvent(Key.CursorDown);

        Assert.True(view.NewKeyDownEvent(Key.CursorRight));
        Assert.True(view.IsExpanded("b"));
        Assert.True(view.NewKeyDownEvent(Key.CursorLeft));
        Assert.False(view.IsExpanded("b"));
    }

    [Fact(DisplayName = "刷新时位于尾部则跟到新的尾部")]
    public void A_refresh_at_the_tail_follows_the_new_tail()
    {
        ProcessTimelineView view = Timeline();
        view.Show(Many(20));
        view.NewKeyDownEvent(Key.End);
        Assert.Equal(10, view.Viewport.Y);

        view.Show(Many(22));

        Assert.Equal(12, view.ContentRows - 10);
        Assert.Equal(12, view.Viewport.Y);
    }

    [Fact(DisplayName = "首次展开由项给出")]
    public void Initially_expanded_items_show_their_body()
    {
        ProcessTimelineView view = Timeline();
        view.Show(new PageSegment.Timeline(
        [
            new PageTimelineItem("一", "头部", "正文", Tone.Normal, Tone.Normal, Expanded: true),
        ])
        { Key = "test" });

        Assert.True(view.IsExpanded("一"));
        Assert.Equal(2, view.ContentRows);
    }

    /// <summary>已排布的时间线视图。</summary>
    private static ProcessTimelineView Timeline()
    {
        ProcessTimelineView view = new() { Width = 40, Height = 10 };
        view.Layout(new System.Drawing.Size(40, 10));

        return view;
    }

    /// <summary>按给定条数生成全部折叠的时间线。</summary>
    /// <param name="count">条目数。</param>
    private static PageSegment.Timeline Many(int count) =>
        new(
        [
            .. Enumerable.Range(0, count).Select(index =>
                new PageTimelineItem($"#{index}", $"头部 {index}", "正文", Tone.Normal, Tone.Normal, Expanded: false)),
        ])
        {
            Key = "tail",
        };

    /// <summary>两项时间线，第二项带长正文。</summary>
    /// <param name="key">段的稳定标识。</param>
    /// <param name="body">第二项的正文。</param>
    private static PageSegment.Timeline Segment(string key, string body) =>
        new(
        [
            new PageTimelineItem("a", "思考", "短", Tone.Normal, Tone.Normal, Expanded: false),
            new PageTimelineItem("b", "工具", body, Tone.Normal, Tone.Normal, Expanded: false),
        ])
        {
            Key = key,
        };
}
