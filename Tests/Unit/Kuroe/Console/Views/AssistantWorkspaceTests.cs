using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>助手工作区接受对话数据并保留同一会话的输入，视图本身不调用页面端口。
/// 会话项与消息都取统一的内容契约：会话项是清单条目，消息是内容行。</summary>
public sealed class AssistantWorkspaceTests
{
    [Fact(DisplayName = "发送按钮位于输入栏内并具有可绘制的尺寸")]
    public void Send_button_lays_out_inside_the_composer()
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
    public void Show_accepts_a_chat_workspace()
    {
        AssistantWorkspaceView view = new();

        view.Show(Chat(), [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);

        Assert.True(view.Visible);
    }

    [Fact(DisplayName = "会话项按内容契约的稳定标识复原选中项")]
    public void The_current_session_entry_is_selected_by_key()
    {
        AssistantWorkspaceView view = new() { Width = 80, Height = 20 };

        view.Show(Chat(), [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);
        view.Layout();

        // 左栏在操作列表之前加入，因而首个列表视图即会话栏
        ListView sessions = Descendants(view).OfType<ListView>().First();
        Assert.Equal(1, sessions.SelectedItem);
    }

    private static IEnumerable<View> Descendants(View view) =>
        view.SubViews.SelectMany(child => new[] { child }.Concat(Descendants(child)));

    /// <summary>一份对话工作区：首项为新建会话，其后是当前会话的条目，消息与输入栏按统一契约给出。</summary>
    private static PageChat Chat() =>
        new(
            "session-1",
            "第一次对话",
            [new ContentLine("模型：示例模型 · 回复语言：zh-CN", Tone.Hint)],
            [
                PageEntry.Command(AssistantLines.NewSessionEntry, Tone.Menu, PageCommand.NewSession),
                new PageEntry(
                    "session-1",
                    "会话一",
                    Tone.Running,
                    PageRowAction.Run(new PageCommand(PageCommandKind.SelectSession, "session-1"), PageNames.Assistant)),
            ],
            [new ChatMessage([new ContentLine("用户", Tone.Section), new ContentLine("你好", Tone.Normal)], true)],
            new ChatComposer(
                CommandLabels.Send,
                AssistantLines.ComposerHint,
                true,
                AssistantLines.ComposerBusy,
                PageCommand.SendMessage));
}