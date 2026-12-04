using Terminal.Gui.Views;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>助手工作区接受对话数据并保留同一会话的输入，视图本身不调用页面端口。</summary>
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

    private static IEnumerable<View> Descendants(View view) =>
        view.SubViews.SelectMany(child => new[] { child }.Concat(Descendants(child)));

    private static PageChat Chat() =>
        new(
            "session-1",
            "第一次对话",
            [new ContentLine("模型：示例模型 · 回复语言：zh-CN", Tone.Hint)],
            [new ChatEntry(AssistantLines.NewSessionEntry, Tone.Menu, false, PageRowAction.Run(PageCommand.NewSession))],
            [new ChatMessage(AssistantLines.User, Tone.Input, "你好", Tone.Normal, true)],
            new ChatComposer(CommandLabels.Send, AssistantLines.ComposerHint, true, AssistantLines.ComposerBusy, PageCommand.SendMessage));

    [Fact(DisplayName = "助手工作区接受对话数据与页面操作")]
    public void Show_accepts_a_chat_workspace()
    {
        PageChat chat = new(
            "session-1",
            "第一次对话",
            [new ContentLine("模型：示例模型 · 回复语言：zh-CN", Tone.Hint)],
            [
                new ChatEntry(
                    AssistantLines.NewSessionEntry,
                    Tone.Menu,
                    false,
                    PageRowAction.Run(PageCommand.NewSession)),
                new ChatEntry(
                    "● 第一次对话",
                    Tone.Running,
                    true,
                    PageRowAction.Run(new PageCommand(PageCommandKind.SelectSession, "session-1"))),
            ],
            [new ChatMessage(AssistantLines.User, Tone.Input, "你好", Tone.Normal, true)],
            new ChatComposer(
                CommandLabels.Send,
                AssistantLines.ComposerHint,
                true,
                AssistantLines.ComposerBusy,
                PageCommand.SendMessage));
        AssistantWorkspaceView view = new();

        view.Show(chat, [new PageMenuItem(PageNames.Refresh, PageAction.Refresh)]);

        Assert.True(view.Visible);
    }
}