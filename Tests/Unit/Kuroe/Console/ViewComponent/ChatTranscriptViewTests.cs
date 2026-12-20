using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Console.ViewComponent;
using Kuroe.Console.ViewModel;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>消息流：折叠块只显示头部，展开后完整换行且不截断；当前块用方向键移动，
/// Enter、空格与左右键展开折叠，同一会话刷新保留展开与选中，切换会话重置；
/// 位于尾部时新内容自动跟随，向上滚动后保留当前位置，滚回底部后继续跟随。</summary>
public sealed class ChatTranscriptViewTests
{
    [Fact(DisplayName = "折叠块只显示头部，展开后完整换行且不截断")]
    public void ExpandingAShowsTheFullBodyWithoutTruncation()
    {
        ChatTranscriptView view = Transcript(out TranscriptViewModel model);
        string longText = new('长', 120);
        model.Show([Assistant(longText)], "session-1");

        Assert.Equal("message:0:part:0", view.SelectedKey);
        Assert.True(view.ContentRows > 1);
        Assert.True(view.NewKeyDownEvent(Key.Enter));
        Assert.True(view.IsExpanded("message:0:part:0"));

        string body = string.Concat(Enumerable.Range(0, view.ContentRows).Select(view.TextAt))
            .Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains(longText, body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "同一会话刷新保留展开与选中，切换会话重置")]
    public void ExpansionAndSelectionSurviveARefreshOfTheSameSession()
    {
        ChatTranscriptView view = Transcript(out TranscriptViewModel model);
        ChatMessage message = Assistant("正文");
        model.Show([message], "session-1");
        view.NewKeyDownEvent(Key.CursorDown);
        view.NewKeyDownEvent(Key.Space);

        Assert.True(view.IsExpanded("message:0:part:0"));
        model.Show([message], "session-1");

        Assert.True(view.IsExpanded("message:0:part:0"));
        Assert.Equal("message:0:part:0", view.SelectedKey);

        model.Show([message], "session-2");

        Assert.False(view.IsExpanded("message:0:part:0"));
        Assert.Equal("message:0:part:0", view.SelectedKey);
    }

    [Fact(DisplayName = "左右键展开与折叠当前块")]
    public void LeftAndRightKeysToggleTheSelectedBlock()
    {
        ChatTranscriptView view = Transcript(out TranscriptViewModel model);
        model.Show([Assistant("正文")], "session-1");

        Assert.True(view.NewKeyDownEvent(Key.CursorRight));
        Assert.True(view.IsExpanded("message:0:part:0"));
        Assert.True(view.NewKeyDownEvent(Key.CursorLeft));
        Assert.False(view.IsExpanded("message:0:part:0"));
    }

    [Fact(DisplayName = "流式块按标识更新并保留展开状态")]
    public void StreamingBlocksUpdateInPlace()
    {
        ChatTranscriptView view = Transcript();
        TranscriptViewModel model = new();
        view.Bind(model);
        model.BeginStream(Stream());
        ChatPart.Block first = new(
            "stream:reasoning:0",
            AssistantLines.Thinking,
            Tone.Hint,
            "先",
            Tone.Normal,
            Expanded: false);
        model.UpsertBlock(first);

        Assert.Equal("stream:reasoning:0", view.SelectedKey);
        Assert.True(view.NewKeyDownEvent(Key.Enter));
        Assert.True(view.IsExpanded("stream:reasoning:0"));

        model.UpsertBlock(first with { Body = "先想" });

        Assert.True(view.IsExpanded("stream:reasoning:0"));
        string body = string.Concat(Enumerable.Range(0, view.ContentRows).Select(view.TextAt));
        Assert.Contains("先想", body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "位于尾部时流式输出跟随到新的尾部")]
    public void StreamingAtTheTailFollowsTheNewTail()
    {
        ChatTranscriptView view = Transcript();
        TranscriptViewModel model = new();
        view.Bind(model);
        model.Show(Many(), "session-1");
        Draw(view);
        int tail = view.Viewport.Y;
        Assert.True(tail > 0);

        model.BeginStream(Stream());
        model.UpsertBlock(Reasoning());
        model.AppendReply("回复正文");
        model.RevealNext(100);
        Draw(view);

        Assert.Equal(view.ContentRows - view.Viewport.Height, view.Viewport.Y);
        Assert.True(view.Viewport.Y > tail);
    }

    [Fact(DisplayName = "向上滚动后流式输出保持当前位置")]
    public void StreamingWhileScrolledUpKeepsThePosition()
    {
        ChatTranscriptView view = Transcript();
        TranscriptViewModel model = new();
        view.Bind(model);
        model.Show(Many(), "session-1");
        Draw(view);
        Assert.True(view.NewKeyDownEvent(Key.PageUp));
        int offset = view.Viewport.Y;
        Assert.True(offset < view.ContentRows - view.Viewport.Height);

        model.BeginStream(Stream());
        model.UpsertBlock(Reasoning());
        model.AppendReply("回复正文");
        model.RevealNext(100);
        Draw(view);

        Assert.Equal(offset, view.Viewport.Y);
    }

    [Fact(DisplayName = "向上滚动后刷新同一会话保持当前位置")]
    public void ShowingTheSameConversationWhileScrolledUpKeepsThePosition()
    {
        ChatTranscriptView view = Transcript();
        TranscriptViewModel model = new();
        view.Bind(model);
        model.Show(Many(), "session-1");
        Draw(view);
        Assert.True(view.NewKeyDownEvent(Key.PageUp));
        int offset = view.Viewport.Y;

        model.Show(Many(), "session-1");
        Draw(view);

        Assert.Equal(offset, view.Viewport.Y);
    }

    [Fact(DisplayName = "滚回底部后继续跟随新内容")]
    public void ReturningToTheTailResumesFollowing()
    {
        ChatTranscriptView view = Transcript();
        TranscriptViewModel model = new();
        view.Bind(model);
        model.Show(Many(), "session-1");
        Draw(view);
        Assert.True(view.NewKeyDownEvent(Key.PageUp));
        Assert.True(view.NewKeyDownEvent(Key.End));

        model.BeginStream(Stream());
        model.UpsertBlock(Reasoning());
        Draw(view);

        Assert.Equal(view.ContentRows - view.Viewport.Height, view.Viewport.Y);
    }

    [Fact(DisplayName = "向上滚动后滚轮输入不再被拉回底部")]
    public void ScrollingUpByWheelStopsFollowing()
    {
        ChatTranscriptView view = Transcript();
        TranscriptViewModel model = new();
        view.Bind(model);
        model.Show(Many(), "session-1");
        Draw(view);
        view.NewMouseEvent(new Mouse
        {
            Flags = MouseFlags.WheeledUp,
            Position = new System.Drawing.Point(0, 0),
        });
        int offset = view.Viewport.Y;
        Assert.True(offset < view.ContentRows - view.Viewport.Height);

        model.UpsertBlock(Reasoning());
        Draw(view);

        Assert.Equal(offset, view.Viewport.Y);
    }

    /// <summary>已排布的消息流视图。</summary>
    private static ChatTranscriptView Transcript()
    {
        ChatTranscriptView view = new() { Width = 40, Height = 10 };
        view.Layout(new System.Drawing.Size(40, 10));

        return view;
    }

    /// <summary>已绑定指定消息流 ViewModel 的已排布视图。</summary>
    private static ChatTranscriptView Transcript(out TranscriptViewModel model)
    {
        model = new TranscriptViewModel();
        return Transcript(model);
    }

    /// <summary>已绑定消息流 ViewModel 的已排布视图。</summary>
    private static ChatTranscriptView Transcript(TranscriptViewModel model)
    {
        ChatTranscriptView view = Transcript();
        view.Bind(model);

        return view;
    }

    /// <summary>触发一次绘制，模拟界面重绘。</summary>
    private static void Draw(ChatTranscriptView view) => view.Draw(new DrawContext());

    /// <summary>若干条消息，总行数超过可见高度。</summary>
    private static IReadOnlyList<ChatMessage> Many() =>
        [.. Enumerable.Range(0, 20).Select(index => new ChatMessage(
            FromUser: true,
            [
                ChatPart.Text.Of(
                [
                    new PageLine(AssistantLines.User, Tone.Section),
                    new PageLine($"消息 {index}", Tone.Normal),
                ]),
            ]))];

    /// <summary>一条正在输出的助手消息。</summary>
    private static ChatMessage Stream() =>
        new(
            FromUser: false,
            [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]);

    /// <summary>一条流式思考块。</summary>
    private static ChatPart.Block Reasoning() =>
        new(
            "stream:reasoning:0",
            AssistantLines.Thinking,
            Tone.Hint,
            "先想",
            Tone.Normal,
            Expanded: false);

    /// <summary>一条带单个思考块的助手消息。</summary>
    private static ChatMessage Assistant(string reasoning) =>
        new(
            FromUser: false,
            [
                ChatPart.Text.Of(
                [
                    new PageLine(AssistantLines.Assistant, Tone.Section),
                    new PageLine("答复", Tone.Normal),
                ]),
                new ChatPart.Block(
                    "message:0:part:0",
                    AssistantLines.Thinking,
                    Tone.Hint,
                    reasoning,
                    Tone.Normal,
                    Expanded: false),
            ]);
}
