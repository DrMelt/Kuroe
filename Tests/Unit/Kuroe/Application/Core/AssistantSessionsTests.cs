using Kuroe.Application.Contract;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Xunit;

namespace Kuroe.Application.Tests;

/// <summary>会话历史端口转换：保留文本、思考与工具调用，工具结果按调用标识并入工具调用，
/// 没有配对调用的结果单独保留。</summary>
public sealed class AssistantSessionsTests
{
    [Fact(DisplayName = "历史转换保留思考与工具调用并把结果并入调用")]
    public void HistoryKeepsReasoningAndToolPartsAndPairsResults()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(LlmMessageRole.User, [new LlmContentPart.Text("你好")]),
            new LlmMessage(
                LlmMessageRole.Assistant,
                [
                    new LlmContentPart.Reasoning("先想"),
                    new LlmContentPart.Text("先查"),
                    new LlmContentPart.ToolCall(
                        new ToolName("GetLocalTime"),
                        "{}",
                        new LlmToolCallId("call-1")),
                ]),
            new LlmMessage(
                LlmMessageRole.Tool,
                [
                    new LlmContentPart.ToolResult(new LlmToolCallId("call-1"), "2026-10-18"),
                    new LlmContentPart.ToolResult(new LlmToolCallId("call-2"), "多余结果"),
                ]),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("完成")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, ["你好"]);

        Assert.Equal(2, messages.Count);
        DialogueMessageView user = messages[0];
        Assert.True(user.FromUser);
        Assert.Equal("你好", Assert.IsType<DialoguePartView.Text>(Assert.Single(user.Parts)).Content);
        DialogueMessageView assistant = messages[1];
        Assert.False(assistant.FromUser);
        Assert.Collection(
            assistant.Parts,
            part =>
            {
                DialoguePartView.Reasoning reasoning = Assert.IsType<DialoguePartView.Reasoning>(part);
                Assert.Equal("先想", reasoning.Content);
            },
            part =>
            {
                DialoguePartView.Text text = Assert.IsType<DialoguePartView.Text>(part);
                Assert.Equal("先查", text.Content);
            },
            part =>
            {
                DialoguePartView.ToolCall call = Assert.IsType<DialoguePartView.ToolCall>(part);
                Assert.Equal("GetLocalTime", call.Name);
                Assert.Equal("{}", call.Arguments);
                Assert.Equal("2026-10-18", call.Result);
            },
            part =>
            {
                DialoguePartView.ToolResult result = Assert.IsType<DialoguePartView.ToolResult>(part);
                Assert.Equal("多余结果", result.Content);
            },
            part =>
            {
                DialoguePartView.Text text = Assert.IsType<DialoguePartView.Text>(part);
                Assert.Equal("完成", text.Content);
            });
    }

    [Fact(DisplayName = "记录变化转成中性的回复与可折叠块更新")]
    public void RecordChangesBecomeNeutralStreamUpdates()
    {
        Kernel.TaskModel.Contract.TaskId session = new(1);

        DialogueStreamUpdate.Reply reply = Assert.IsType<DialogueStreamUpdate.Reply>(
            ApplicationAssistantSessions.StreamUpdate(Change(session, LlmRecordFormats.Reply, "回复", "甲", added: true)));
        Assert.Equal("甲", reply.Delta);

        DialogueStreamUpdate.Block reasoning = Assert.IsType<DialogueStreamUpdate.Block>(
            ApplicationAssistantSessions.StreamUpdate(Change(session, LlmRecordFormats.Reasoning, "思考", "先想", added: false)));
        Assert.Equal("stream:reasoning:0", reasoning.Key);
        Assert.Equal("reasoning", reasoning.Kind);
        Assert.Equal("先想", reasoning.Text);

        DialogueStreamUpdate.Block tool = Assert.IsType<DialogueStreamUpdate.Block>(
            ApplicationAssistantSessions.StreamUpdate(Change(session, LlmRecordFormats.Tool, "工具", "GetLocalTime {}\n结果", added: true)));
        Assert.Equal("stream:tool:0", tool.Key);
        Assert.Equal("tool", tool.Kind);
        Assert.Contains("GetLocalTime", tool.Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非回复思考工具记录与空增量不产生流式更新")]
    public void OtherRecordsAndEmptyDeltasProduceNoUpdate()
    {
        Kernel.TaskModel.Contract.TaskId session = new(1);

        Assert.Null(ApplicationAssistantSessions.StreamUpdate(Change(session, LlmRecordFormats.Input, "输入", "内容", added: true)));
        Assert.Null(ApplicationAssistantSessions.StreamUpdate(Change(session, LlmRecordFormats.Reply, "回复", "内容", added: true, delta: string.Empty)));
        Assert.Null(ApplicationAssistantSessions.StreamUpdate(Change(session, LlmRecordFormats.Tool, "工具", "调用", added: false)));
    }

    [Fact(DisplayName = "同一调用标识的多个工具结果按顺序合并到配对结果")]
    public void DuplicateToolResultsWithSameCallIdAreMergedIntoTheCall()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(
                LlmMessageRole.Assistant,
                [
                    new LlmContentPart.ToolCall(
                        new ToolName("file/read/ReadFile"),
                        "{}",
                        new LlmToolCallId("call-1")),
                ]),
            new LlmMessage(
                LlmMessageRole.Tool,
                [
                    new LlmContentPart.ToolResult(new LlmToolCallId("call-1"), "第一段"),
                    new LlmContentPart.ToolResult(new LlmToolCallId("call-1"), "第二段"),
                ]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, []);

        DialogueMessageView assistant = Assert.Single(messages);
        Assert.False(assistant.FromUser);
        DialoguePartView.ToolCall call = Assert.IsType<DialoguePartView.ToolCall>(Assert.Single(assistant.Parts));
        Assert.Equal("file/read/ReadFile", call.Name);
        Assert.Equal("第一段\n第二段", call.Result);
    }

    [Fact(DisplayName = "助手之后的工具结果独立成条，不打乱更早的助手消息")]
    public void ToolResultsAfterAnotherMessageStayIndependent()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("甲")]),
            new LlmMessage(LlmMessageRole.User, [new LlmContentPart.Text("乙")]),
            new LlmMessage(
                LlmMessageRole.Tool,
                [new LlmContentPart.ToolResult(new LlmToolCallId("call-1"), "结果")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, []);

        Assert.Equal(3, messages.Count);
        Assert.Equal("甲", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[0].Parts)).Content);
        Assert.Equal("乙", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[1].Parts)).Content);
        Assert.False(messages[2].FromUser);
        Assert.IsType<DialoguePartView.ToolResult>(Assert.Single(messages[2].Parts));
    }

    [Fact(DisplayName = "用户输入取执行输入，注入消息与补交要求不显示")]
    public void InjectedMessagesAreHiddenAndInputsComeFromExecutionInputs()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(
                LlmMessageRole.User,
                [new LlmContentPart.Text("第一问")],
                LlmMessageOrigin.Runtime),
            new LlmMessage(
                LlmMessageRole.User,
                [new LlmContentPart.Text("第一问")],
                LlmMessageOrigin.Input),
            new LlmMessage(
                LlmMessageRole.User,
                [new LlmContentPart.Text("本轮还缺交回：输出端口「正文」。")],
                LlmMessageOrigin.Runtime),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答一")]),
            new LlmMessage(
                LlmMessageRole.User,
                [new LlmContentPart.Text("第二问")],
                LlmMessageOrigin.Input),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答二")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, ["第一问", "第二问"]);

        Assert.Equal(4, messages.Count);
        Assert.Equal(
            ["第一问", "答一", "第二问", "答二"],
            messages.Select(message => message.Parts.OfType<DialoguePartView.Text>().Single().Content));
        Assert.Equal([true, false, true, false], messages.Select(message => message.FromUser));
        Assert.DoesNotContain(
            messages.SelectMany(message => message.Parts),
            part => part is DialoguePartView.Text text && text.Content.Contains("缺交回", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "旧恢复数据没有来源标记时按输入匹配轮次并隐藏注入消息")]
    public void LegacyMessagesMatchInputsFromTheEnd()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(LlmMessageRole.User, [new LlmContentPart.Text("第一问")]),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答一")]),
            new LlmMessage(LlmMessageRole.User, [new LlmContentPart.Text("这是第 2 轮实施。")]),
            new LlmMessage(LlmMessageRole.User, [new LlmContentPart.Text("第二问")]),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答二")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, ["第一问", "第二问"]);

        Assert.Equal(
            ["第一问", "答一", "第二问", "答二"],
            messages.Select(message => message.Parts.OfType<DialoguePartView.Text>().Single().Content));
    }

    [Fact(DisplayName = "旧恢复数据缺少输入时只保留消息里可匹配的轮次")]
    public void LegacyMessagesWithoutInputsShowUnmatchedText()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(LlmMessageRole.User, [new LlmContentPart.Text("第一问")]),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答一")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, []);

        Assert.Equal(2, messages.Count);
        Assert.Equal("第一问", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[0].Parts)).Content);
        Assert.Equal("答一", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[1].Parts)).Content);
    }

    [Fact(DisplayName = "同一轮的工具与文本合并为一条助手消息，工具结果按失败标记色调依据")]
    public void FailedToolResultsCarryFailedFlag()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(
                LlmMessageRole.Assistant,
                [
                    new LlmContentPart.ToolCall(
                        new ToolName("cmd/Run"),
                        "{}",
                        new LlmToolCallId("call-1")),
                ]),
            new LlmMessage(
                LlmMessageRole.Tool,
                [
                    new LlmContentPart.ToolResult(
                        new LlmToolCallId("call-1"),
                        "{\"ok\":false,\"errors\":[{\"message\":\"坏了\"}]}"),
                ]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, []);

        DialoguePartView.ToolCall call = Assert.IsType<DialoguePartView.ToolCall>(Assert.Single(Assert.Single(messages).Parts));
        Assert.True(call.Failed);
        Assert.Contains("\"ok\":false", call.Result, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "旧恢复数据里的框架工具错误文本也按失败标记")]
    public void LegacyFrameworkToolErrorIsMarkedFailed()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(
                LlmMessageRole.Assistant,
                [new LlmContentPart.ToolCall(new ToolName("cmd/Run"), "{}", new LlmToolCallId("call-1"))]),
            new LlmMessage(
                LlmMessageRole.Tool,
                [new LlmContentPart.ToolResult(new LlmToolCallId("call-1"), "Error: Function failed.")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation, []);

        DialoguePartView.ToolCall call = Assert.IsType<DialoguePartView.ToolCall>(Assert.Single(Assert.Single(messages).Parts));
        Assert.True(call.Failed);
    }

    [Fact(DisplayName = "排空后的轮次输入不参与轮次边界对齐")]
    public void DroppedRoundInputDoesNotShiftLaterTurns()
    {
        LlmConversation conversation = new(
        [
            new LlmMessage(
                LlmMessageRole.User,
                [new LlmContentPart.Text("第一问")],
                LlmMessageOrigin.Input),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答一")]),
            new LlmMessage(
                LlmMessageRole.User,
                [new LlmContentPart.Text("第二问")],
                LlmMessageOrigin.Input),
            new LlmMessage(LlmMessageRole.Assistant, [new LlmContentPart.Text("答二")]),
        ]);

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(
            conversation,
            ["第一问", "第二问"]);

        Assert.Equal(
            ["第一问", "答一", "第二问", "答二"],
            messages.Select(message => message.Parts.OfType<DialoguePartView.Text>().Single().Content));
    }

    [Fact(DisplayName = "连续思考被记录拆块时合并为同一稳定块并给出累计原文")]
    public void SplitReasoningRecordsStayOneStableBlock()
    {
        Kernel.TaskModel.Contract.TaskId session = new(1);
        DialogueStreamTracker tracker = new();
        Kernel.TaskModel.Presentation.Contract.ProcessRecordChange first = Change(session, LlmRecordFormats.Reasoning, "思考", "先想", added: true, index: 0);
        Kernel.TaskModel.Presentation.Contract.ProcessRecordChange grow = Change(session, LlmRecordFormats.Reasoning, "思考", "先想再想", added: false, delta: "再想", index: 0);
        Kernel.TaskModel.Presentation.Contract.ProcessRecordChange split = Change(session, LlmRecordFormats.Reasoning, "思考", "继续想", added: true, index: 1);
        Kernel.TaskModel.Presentation.Contract.ProcessRecordChange reply = Change(session, LlmRecordFormats.Reply, "回复", "答复", added: true, index: 2);
        Kernel.TaskModel.Presentation.Contract.ProcessRecordChange next = Change(session, LlmRecordFormats.Reasoning, "思考", "第二轮思考", added: true, index: 3);

        DialogueStreamUpdate.Block block = Assert.IsType<DialogueStreamUpdate.Block>(tracker.Update(first));
        Assert.Equal("stream:reasoning:0", block.Key);
        Assert.Equal("先想", block.Text);
        block = Assert.IsType<DialogueStreamUpdate.Block>(tracker.Update(grow));
        Assert.Equal("stream:reasoning:0", block.Key);
        Assert.Equal("先想再想", block.Text);
        block = Assert.IsType<DialogueStreamUpdate.Block>(tracker.Update(split));
        Assert.Equal("stream:reasoning:0", block.Key);
        Assert.Equal("先想再想继续想", block.Text);
        Assert.IsType<DialogueStreamUpdate.Reply>(tracker.Update(reply));
        block = Assert.IsType<DialogueStreamUpdate.Block>(tracker.Update(next));
        Assert.Equal("stream:reasoning:3", block.Key);
        Assert.Equal("第二轮思考", block.Text);
    }

    [Fact(DisplayName = "失败工具记录给出警告色调")]
    public void FailedToolRecordGivesWarningTone()
    {
        DialogueStreamUpdate.Block block = Assert.IsType<DialogueStreamUpdate.Block>(
            ApplicationAssistantSessions.StreamUpdate(Change(
                new Kernel.TaskModel.Contract.TaskId(1),
                LlmRecordFormats.Tool,
                "工具",
                "cmd/Run {}\n失败",
                added: true,
                level: Kernel.Execution.Contract.Record.ProcessRecordLevel.Warning)));

        Assert.Equal("stream:tool:0", block.Key);
        Assert.Equal("tool", block.Kind);
        Assert.Equal("cmd/Run {}\n失败", block.Text);
        Assert.Equal(ProcessRecordLevel.Warning, block.Level);
    }

    private static Kernel.TaskModel.Presentation.Contract.ProcessRecordChange Change(
        Kernel.TaskModel.Contract.TaskId session,
        string format,
        string label,
        string text,
        bool added,
        string? delta = null,
        int index = 0,
        Kernel.Execution.Contract.Record.ProcessRecordLevel level =
            Kernel.Execution.Contract.Record.ProcessRecordLevel.Information) =>
        new(
            session,
            index,
            new Kernel.Execution.Contract.Record.ProcessRecordEntry(
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                level,
                format,
                label,
                text,
                string.Empty),
            delta ?? text,
            added);
}
