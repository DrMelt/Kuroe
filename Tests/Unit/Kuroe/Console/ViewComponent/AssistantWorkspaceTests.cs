using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Console.ViewComponent;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>助手工作区接受对话数据并保留同一会话的输入，视图本身不调用页面端口。
/// 会话项与消息都取统一的内容契约：会话项是清单条目，消息是内容行。</summary>
public sealed class AssistantWorkspaceTests
{
    [Fact(DisplayName = "发送按钮位于输入栏内并具有可绘制的尺寸")]
    public void SendButtonLaysOutInsideTheComposer()
    {
        AssistantWorkspaceView view = new() { Width = 80, Height = 20 };
        view.Show(Chat(), [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);

        view.Layout();

        ChatSendView? send = Descendants(view).OfType<ChatSendView>().FirstOrDefault();
        Assert.NotNull(send);
        Assert.True(send.Frame.Width > 0);
        Assert.True(send.GetContentSize().Width > 0, $"content={send.GetContentSize()}");
        Assert.True(send.GetContentSize().Height > 0, $"content={send.GetContentSize()}");
        Assert.True(send.Frame.Height > 0);
        Assert.InRange(send.Frame.Right, 1, view.Frame.Width);
        Assert.InRange(send.Frame.Bottom, 1, view.Frame.Height);
    }

    [Fact(DisplayName = "助手工作区接受对话数据与页面操作")]
    public void ShowAcceptsAChatWorkspace()
    {
        AssistantWorkspaceView view = new();

        view.Show(Chat(), [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);

        Assert.True(view.Visible);
    }

    [Fact(DisplayName = "会话项按内容契约的稳定标识复原选中项")]
    public void TheCurrentSessionEntryIsSelectedByKey()
    {
        AssistantWorkspaceView view = new() { Width = 80, Height = 20 };

        view.Show(Chat(), [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);
        view.Layout();

        // 左栏在操作列表之前加入，因而首个列表视图即会话栏
        ListView sessions = Descendants(view).OfType<ListView>().First();
        Assert.Equal(1, sessions.SelectedItem);
    }

    [Fact(DisplayName = "Tab 顺序覆盖会话栏、消息流、输入栏、发送按钮与操作列表")]
    public void TabCyclesThroughAllWorkspaceSections()
    {
        AssistantWorkspaceView view = new() { Width = 80, Height = 20 };
        view.Show(Chat(), [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);
        view.Layout(new System.Drawing.Size(80, 20));
        ChatInputView composer = Descendants(view).OfType<ChatInputView>().Single();
        ChatTranscriptView transcript = Descendants(view).OfType<ChatTranscriptView>().Single();
        ChatSendView send = Descendants(view).OfType<ChatSendView>().Single();
        ListView sessions = Descendants(view).OfType<ListView>().First();
        ListView operations = Descendants(view).OfType<ListView>().Last();

        view.FocusPrimary();

        List<View> visited = [];
        for (int index = 0; index < 5; index++)
        {
            Assert.True(view.NewKeyDownEvent(Key.Tab));
            visited.Add(Assert.IsType<View>(view.MostFocused, exactMatch: false));
        }

        Assert.Equal([send, operations, sessions, transcript, composer], visited);
        Assert.True(view.NewKeyDownEvent(Key.Tab.WithShift));
        Assert.True(transcript.HasFocus);
    }

    private static IEnumerable<View> Descendants(View view) =>
        view.SubViews.SelectMany(child => new[] { child }.Concat(Descendants(child)));

    /// <summary>一份对话工作区：首项为新建会话，其后是当前会话的条目，消息与输入栏按统一契约给出。</summary>
    private static PageChat Chat() =>
        new(
            "session-1",
            "第一次对话",
            [new PageLine("模型：示例模型 · 回复语言：zh-CN", Tone.Hint)],
            [
                PageEntry.Command(AssistantLines.NewSessionEntry, Tone.Menu, PageCommand.NewSession),
                new PageEntry(
                    "session-1",
                    "会话一",
                    Tone.Running,
                    PageRowAction.Run(new PageCommand(PageCommandKind.SelectSession, "session-1"), PageNames.Assistant)),
            ],
            [new ChatMessage(true, [ChatPart.Text.Of([new PageLine("用户", Tone.Section), new PageLine("你好", Tone.Normal)])])],
            new ChatComposer(
                CommandLabels.Send,
                AssistantLines.ComposerHint,
                true,
                AssistantLines.ComposerBusy,
                PageCommand.SendMessage));
}