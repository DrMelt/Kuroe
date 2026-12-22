using Kuroe.Application.Contract;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Xunit;

namespace Kuroe.Application.Tests;

/// <summary>会话历史端口转换：保留文本、思考与工具调用，工具结果按调用标识并入工具调用，
/// 没有配对调用的结果单独保留。</summary>
public sealed class TuiAssistantSessionsTests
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

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation);

        Assert.Equal(3, messages.Count);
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
            });
        Assert.Equal("完成", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[2].Parts)).Content);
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

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation);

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

        List<DialogueMessageView> messages = ApplicationAssistantSessions.Messages(conversation);

        Assert.Equal(3, messages.Count);
        Assert.Equal("甲", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[0].Parts)).Content);
        Assert.Equal("乙", Assert.IsType<DialoguePartView.Text>(Assert.Single(messages[1].Parts)).Content);
        Assert.False(messages[2].FromUser);
        Assert.IsType<DialoguePartView.ToolResult>(Assert.Single(messages[2].Parts));
    }

    private static Kernel.TaskModel.Presentation.Contract.ProcessRecordChange Change(
        Kernel.TaskModel.Contract.TaskId session,
        string format,
        string label,
        string text,
        bool added,
        string? delta = null) =>
        new(
            session,
            0,
            new Kernel.Execution.Contract.Record.ProcessRecordEntry(
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                Kernel.Execution.Contract.Record.ProcessRecordLevel.Information,
                format,
                label,
                text,
                string.Empty),
            delta ?? text,
            added);
}
