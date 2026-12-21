using Kuroe.Console.PortContract;
using Kuroe.Console.ViewModel;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Console.Tests.ViewModel;

/// <summary>会话页运行态：回复、思考与工具更新进入同一条流式消息，可折叠块按稳定标识更新并保留展开状态，
/// 结束事件只收一次，属于其它会话的更新忽略。</summary>
public sealed class ConversationViewModelTests
{
    private static readonly TaskId Session = new(1);

    [Fact(DisplayName = "回复更新开始流式消息并按帧推进待显示文本")]
    public void ReplyUpdatesStartAndAdvanceStreamingText()
    {
        ConversationViewModel model = Model();

        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "甲"));
        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "乙"));
        Assert.Equal("甲乙", StreamingVisible(model));
        model.EndStream();
        Assert.Equal("甲乙", StreamingVisible(model));
    }

    [Fact(DisplayName = "思考与工具更新进入同一条流式消息并给出可折叠块")]
    public void ReasoningAndToolUpdatesStreamFoldedBlocks()
    {
        ConversationViewModel model = Model();

        model.ApplyStream(new DialogueStreamUpdate.Block(
            Session,
            AssistantLines.ReasoningBlock("stream:reasoning:0", "先想")));
        model.ApplyStream(new DialogueStreamUpdate.Block(
            Session,
            AssistantLines.ReasoningBlock("stream:reasoning:0", "先想再想")));
        model.ApplyStream(new DialogueStreamUpdate.Block(
            Session,
            AssistantLines.ToolBlock("stream:tool:1", "GetLocalTime {}\n2026-10-18", ProcessRecordLevel.Information)));

        ChatMessage streaming = Assert.Single(model.Transcript.Messages);
        IReadOnlyList<ChatPart.Block> blocks = PageViews.Blocks(streaming);
        Assert.Equal(2, blocks.Count);
        Assert.All(blocks, block => Assert.False(block.Expanded));
        Assert.Equal("stream:reasoning:0", blocks[0].Key);
        Assert.Equal(AssistantLines.Thinking, blocks[0].Header);
        Assert.Equal("先想再想", blocks[0].Body);
        Assert.Equal("stream:tool:1", blocks[1].Key);
        Assert.Equal(AssistantLines.ToolHeader("GetLocalTime"), blocks[1].Header);
        Assert.Contains("GetLocalTime", blocks[1].Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "同一会话刷新保留展开与选中，切换会话重置")]
    public void RefreshKeepsExpansionAndSelectionAndSwitchResets()
    {
        ConversationViewModel model = Model();
        ChatMessage message = Assistant("正文");
        model.Show(Chat([message], "session-1"));
        model.Transcript.Select("message:0:part:0");
        model.Transcript.ToggleSelected();

        Assert.True(model.Transcript.IsExpanded("message:0:part:0"));
        model.Show(Chat([message], "session-1"));
        Assert.True(model.Transcript.IsExpanded("message:0:part:0"));
        Assert.Equal("message:0:part:0", model.Transcript.SelectedKey);

        model.Show(Chat([message], "session-2"));
        Assert.False(model.Transcript.IsExpanded("message:0:part:0"));
    }

    [Fact(DisplayName = "内容段按原始顺序进入消息流")]
    public void PartsKeepTheirOriginalOrder()
    {
        ConversationViewModel model = Model();
        ChatMessage message = new(
            FromUser: false,
            [
                ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)]),
                AssistantLines.ReasoningBlock("r", "先想"),
                ChatPart.Text.Of([new PageLine("中间文本", Tone.Normal)]),
                AssistantLines.ToolBlock("t", "GetLocalTime {}\n结果", ProcessRecordLevel.Information),
            ]);
        model.Show(Chat([message], "session-1"));

        Assert.Collection(
            model.Transcript.Messages[0].Parts,
            part => Assert.IsType<ChatPart.Text>(part),
            part => Assert.IsType<ChatPart.Block>(part),
            part => Assert.Equal("中间文本", Assert.IsType<ChatPart.Text>(part).Lines[0].Text),
            part => Assert.IsType<ChatPart.Block>(part));
    }

    [Fact(DisplayName = "同一会话流式期间刷新保留流式消息与待显示文本")]
    public void RefreshDuringStreamingKeepsBufferedTextAndStreamingMessage()
    {
        ConversationViewModel model = Model();
        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "甲乙丙"));
        model.Show(Chat([], Session.Value, enabled: false));

        Assert.Equal(3, model.Transcript.PendingTextLength);
        model.Transcript.FlushPending();
        ChatMessage streaming = Assert.Single(model.Transcript.Messages);
        Assert.Equal(
            "甲乙丙",
            Assert.Single(streaming.Parts.OfType<ChatPart.Text>().Skip(1)).Lines[0].Text);

        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "丁"));
        model.Transcript.FlushPending();
        streaming = Assert.Single(model.Transcript.Messages);
        Assert.Equal(
            "甲乙丙丁",
            Assert.Single(streaming.Parts.OfType<ChatPart.Text>().Skip(1)).Lines[0].Text);
    }

    [Fact(DisplayName = "轮次收口后刷新把流式块的展开与选中衔接到历史块")]
    public void RefreshAfterEndStreamCarriesExpansionToHistoryBlocks()
    {
        ConversationViewModel model = Model();
        model.ApplyStream(new DialogueStreamUpdate.Block(
            Session,
            AssistantLines.ReasoningBlock("stream:reasoning:0", "先想")));
        model.Transcript.Select("stream:reasoning:0");
        model.Transcript.ToggleSelected();
        model.EndStream();

        model.Show(Chat([Assistant("先想")], Session.Value));

        Assert.True(model.Transcript.IsExpanded("message:0:part:0"));
        Assert.Equal("message:0:part:0", model.Transcript.SelectedKey);
    }

    [Fact(DisplayName = "属于其它会话的增量与空增量不进入消息流")]
    public void OtherSessionsAndEmptyDeltasAreIgnored()
    {
        ConversationViewModel model = Model();
        int messages = model.Transcript.Messages.Count;

        model.ApplyStream(new DialogueStreamUpdate.Reply(new TaskId(2), "别处"));
        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, string.Empty));
        model.ApplyStream(new DialogueStreamUpdate.Block(new TaskId(2), AssistantLines.ReasoningBlock("x", "别想")));

        Assert.Equal(messages, model.Transcript.Messages.Count);
    }

    [Fact(DisplayName = "当前轮输入先显示为用户消息，助手消息随后才出现")]
    public void InputStreamShowsUserMessageBeforeAssistant()
    {
        ConversationViewModel model = Model();

        model.ApplyStream(new DialogueStreamUpdate.Input(Session, "写说明"));

        ChatMessage input = Assert.Single(model.Transcript.Messages);
        Assert.True(input.FromUser);
        Assert.Equal(["用户", "写说明"], TextLines(input));

        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "好的"));
        model.Transcript.FlushPending();
        Assert.Collection(
            model.Transcript.Messages,
            message => Assert.True(message.FromUser),
            message =>
            {
                Assert.False(message.FromUser);
                Assert.Equal("好的", Assert.Single(message.Parts.OfType<ChatPart.Text>().Skip(1)).Lines[0].Text);
            });
    }

    [Fact(DisplayName = "没有会话标识时首条输入对齐新会话并只显示输入")]
    public void FirstInputAdoptsEmptySessionKey()
    {
        ConversationViewModel model = new(() => new ChatMessage(
            FromUser: false,
            [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]));
        model.Show(Chat([], string.Empty, enabled: false));

        model.ApplyStream(new DialogueStreamUpdate.Input(Session, "新会话"));

        Assert.Equal(Session.Value, model.Key);
        Assert.Equal(Session.Value, model.Transcript.ConversationKey);
        ChatMessage input = Assert.Single(model.Transcript.Messages);
        Assert.True(input.FromUser);
    }

    [Fact(DisplayName = "流式刷新不重复显示带运行标记的尾部快照")]
    public void RefreshDuringStreamingFiltersLiveTailMessages()
    {
        ConversationViewModel model = Model();
        model.ApplyStream(new DialogueStreamUpdate.Input(Session, "写说明"));
        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "好的"));

        ChatMessage live = new(FromUser: true, [ChatPart.Text.Of([new PageLine("用户", Tone.Section)])]) { Live = true };
        ChatMessage history = new(FromUser: false, [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]);
        model.Show(Chat([history, live], Session.Value, enabled: false));

        Assert.Collection(
            model.Transcript.Messages,
            message => Assert.False(message.FromUser),
            message => Assert.True(message.FromUser),
            message => Assert.False(message.FromUser));
    }

    [Fact(DisplayName = "轮次完成后启用输入栏的快照替换流式状态")]
    public void CompletedSnapshotReplacesStreamingState()
    {
        ConversationViewModel model = Model();
        model.ApplyStream(new DialogueStreamUpdate.Input(Session, "写说明"));
        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "好的"));
        model.Transcript.FlushPending();

        ChatMessage asked = new(FromUser: true, [ChatPart.Text.Of([new PageLine(AssistantLines.User, Tone.Section)])]);
        ChatMessage answered = new(FromUser: false, [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]);
        model.Show(Chat([asked, answered], Session.Value));

        Assert.Equal(2, model.Transcript.Messages.Count);
        Assert.Collection(
            model.Transcript.Messages,
            message => Assert.True(message.FromUser),
            message => Assert.False(message.FromUser));
    }

    [Fact(DisplayName = "结束后刷新显示完整历史并保留尾部消息")]
    public void RefreshAfterEndStreamShowsHistoricalTailMessages()
    {
        ConversationViewModel model = Model();
        model.ApplyStream(new DialogueStreamUpdate.Input(Session, "写说明"));
        model.ApplyStream(new DialogueStreamUpdate.Reply(Session, "好的"));
        model.EndStream();

        ChatMessage history = new(FromUser: true, [ChatPart.Text.Of([new PageLine("用户", Tone.Section)])]);
        ChatMessage input = new(FromUser: true, [ChatPart.Text.Of([new PageLine("用户", Tone.Section)])]);
        ChatMessage state = new(FromUser: false, [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]);
        model.Show(Chat([history, input, state], Session.Value));

        Assert.Equal(3, model.Transcript.Messages.Count);
        Assert.True(model.Transcript.Messages[1].FromUser);
        Assert.False(model.Transcript.Messages[2].FromUser);
    }

    private static ConversationViewModel Model()
    {
        ConversationViewModel model = new(() => new ChatMessage(
            FromUser: false,
            [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]));
        model.Show(Chat());

        return model;
    }

    private static PageChat Chat() => Chat([], Session.Value);

    private static PageChat Chat(IReadOnlyList<ChatMessage> messages, string key, bool enabled = true) => new(
        key,
        "会话",
        [PageLine.Plain("模型：示例")],
        [],
        messages,
        new ChatComposer("输入", "提示", enabled, "原因", PageCommand.SendMessage));

    private static ChatMessage Assistant(string reasoning) => new(
        FromUser: false,
        [
            ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)]),
            AssistantLines.ReasoningBlock("message:0:part:0", reasoning),
        ]);

    private static IReadOnlyList<string> TextLines(ChatMessage message) =>
        [.. message.Parts.OfType<ChatPart.Text>().Select(part => part.Lines[0].Text)];

    private static string StreamingVisible(ConversationViewModel model)
    {
        model.Transcript.FlushPending();
        ChatMessage streaming = model.Transcript.Messages[^1];
        ChatPart.Text reply = Assert.Single(
            streaming.Parts.OfType<ChatPart.Text>().Skip(1));
        return reply.Lines[0].Text;
    }
}
