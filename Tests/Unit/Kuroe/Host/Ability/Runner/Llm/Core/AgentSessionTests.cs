using System.Runtime.CompilerServices;
using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.Conversation;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>MAF 会话的捕获与恢复、用量与过程记录、未知工具继续与历史规范化。</summary>
public sealed class AgentSessionTests
{
    [Fact(DisplayName = "会话捕获与恢复往返历史")]
    public async Task SessionCaptureAndRestoreRoundTripTheHistory()
    {
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client);

        LlmAgentSessionPayload captured = await AgentSessionCodec.CaptureAsync(
            created.Agent,
            created.AgentSession,
            "fake",
            CancellationToken.None);
        LlmAgentSessionPayload decoded = AgentSessionCodec.Decode(AgentSessionCodec.Encode(captured));
        AgentSession restored = await AgentSessionCodec.RestoreAsync(created.Agent, decoded, CancellationToken.None);

        List<ChatMessage> messages = created.Provider.GetMessages(restored);
        Assert.Equal("fake", decoded.Model);
        Assert.Equal("开始", Assert.Single(messages).Text);
    }

    [Fact(DisplayName = "会话恢复负载保留非 ASCII 字符")]
    public async Task TheRestorePayloadKeepsNonAsciiCharacters()
    {
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client);
        LlmAgentSessionPayload captured = await AgentSessionCodec.CaptureAsync(
            created.Agent,
            created.AgentSession,
            "模型",
            CancellationToken.None);

        ExecutionPayload restore = AgentSessionCodec.Encode(captured);

        Assert.Contains("开始", restore.Payload);
        Assert.DoesNotContain("\\u", restore.Payload);
    }

    [Fact(DisplayName = "带种子的会话把轮次输入追加到恢复历史")]
    public async Task ASeededSessionAppendsTheRoundInputToTheRestoredHistory()
    {
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client);
        LlmAgentSessionPayload captured = await AgentSessionCodec.CaptureAsync(
            created.Agent,
            created.AgentSession,
            "fake",
            CancellationToken.None);

        (ChatClientAgent agent, InMemoryChatHistoryProvider provider, ExecutionChatClient executionClient) =
            CreateAgent(client, TestRecordEntry.Create(), tools: null);
        AgentSession restored = await AgentSessionCodec.RestoreAsync(
            agent,
            AgentSessionCodec.Decode(AgentSessionCodec.Encode(captured)),
            CancellationToken.None);

        ExecutionRequest request = new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("回话"),
            LlmExecutionReports.Executor,
            [],
            [new ExecutionInputValue(new ExecutionPortName("回答"), "追问", null)],
            []);
        ExecutionHistory history = new(
            request,
            new LlmExecutionParameters(null, [], [], new Dictionary<string, IReadOnlyDictionary<string, string>>(), "fake")
            {
                PromptInputs = [new ExecutionPortName("回答")],
            });
        List<ChatMessage> messages = provider.GetMessages(restored);
        history.LayOut(messages);
        provider.SetMessages(restored, messages);

        Session session = new(
            agent,
            restored,
            provider,
            history,
            TestRecordEntry.Create(),
            executionClient,
            restored: false);

        await session.AskAsync(null, CancellationToken.None);

        Assert.Equal(["开始", "追问"], client.Requests[^1].Select(message => message.Text));
    }

    [Fact(DisplayName = "已消费请求记录用量与内容")]
    public async Task AConsumedRequestRecordsUsageAndContent()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        FakeClient client = new(_ => UsageReply("先想", "再答"));
        TestSession created = await CreateSession(client, recordWriter);

        await created.Session.AskAsync("问题", CancellationToken.None);

        Assert.Equal(1, created.Client.Usage.RequestCount);
        Assert.Equal(15, created.Client.Usage.Tokens.Total);
        Assert.Equal(10, created.Client.Usage.ContextTokens);
        Assert.Equal(
            ["输入", "思考", "回复"],
            recordWriter.Entries.Select(entry => entry.Label));
        Assert.Equal(["问题", "先想", "再答"], recordWriter.Entries.Select(entry => entry.Text));
    }

    [Fact(DisplayName = "输入只记录并清空当前活动")]
    public async Task InputIsRecordedWithoutBeingPublishedAndClearsProgress()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        List<string> progress = [];
        List<string> published = [];
        recordWriter.ProgressReported += progress.Add;
        recordWriter.EntryAppended += entry => published.Add(entry.Label);
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client, recordWriter);

        await created.Session.AskAsync("问题", CancellationToken.None);

        Assert.Contains(recordWriter.Entries, entry => entry.Label == "输入" && entry.Text == "问题");
        Assert.DoesNotContain("输入", published);
        Assert.Contains(progress, text => text.Length == 0);
    }

    [Fact(DisplayName = "空回复丢弃该轮")]
    public async Task AnEmptyReplyDiscardsTheRound()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        FakeClient client = new(_ => new ChatResponse());
        TestSession created = await CreateSession(client, recordWriter);

        await created.Session.AskAsync("问题", CancellationToken.None);

        List<ChatMessage> messages = created.Provider.GetMessages(created.AgentSession);
        Assert.Equal("开始", Assert.Single(messages).Text);
        Assert.Contains(recordWriter.Entries, entry => entry.Label == "丢弃");
    }

    [Fact(DisplayName = "未知工具不停止该轮")]
    public async Task AnUnknownToolDoesNotStopTheRound()
    {
        FakeClient client = new(
            _ => Reply(new FunctionCallContent("call-1", "missing")),
            _ => Reply("完成"));
        TestSession created = await CreateSession(client);

        await created.Session.AskAsync("问题", CancellationToken.None);

        List<ChatMessage> messages = created.Provider.GetMessages(created.AgentSession);
        Assert.Equal(2, client.Requests.Count);
        Assert.Contains(
            messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>(),
            result => result.CallId == "call-1");
    }

    [Fact(DisplayName = "失败工具返回错误结果并继续")]
    public async Task AFailingToolReturnsAnErrorResultAndContinues()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolSet tools = new([FakeFunction()], new ToolJson());
        IReadOnlyList<AIFunction> functions = tools.Build(recordWriter, [new ToolPath("GetLocalTime")], TestTime.Clock());
        FakeClient client = new(
            _ => Reply(new FunctionCallContent("call-1", "GetLocalTime")),
            _ => Reply("完成"));
        TestSession created = await CreateSession(client, recordWriter, functions);

        await created.Session.AskAsync("问题", CancellationToken.None);

        List<ChatMessage> messages = created.Provider.GetMessages(created.AgentSession);
        Assert.Equal(2, client.Requests.Count);
        FunctionResultContent result = Assert.Single(
            messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>());
        Assert.Equal("call-1", result.CallId);
        Assert.NotEmpty(Assert.IsType<string>(result.Result));
    }

    [Fact(DisplayName = "未知负载格式被拒绝")]
    public void AnUnknownPayloadFormatIsRejected()
    {
        ExecutionPayload payload = new("llm.session.v2", "{}");

        Assert.Throws<FormatException>(() => AgentSessionCodec.Decode(payload));
    }

    [Fact(DisplayName = "失败请求把输入保留在恢复载荷中")]
    public async Task AFailedRequestKeepsTheInputInTheRestorePayload()
    {
        FakeClient client = new(_ => throw new InvalidOperationException("请求失败"));
        TestSession created = await CreateSession(client);

        ErrorOr<Success> outcome = await created.Session.AskAsync("问题", CancellationToken.None);

        outcome.AssertErrorCode(LlmErrorCodes.Request);
        LlmAgentSessionPayload payload = await created.Session.CreateRestoreDataAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("没有恢复载荷。");
        AgentSession restored = await AgentSessionCodec.RestoreAsync(created.Agent, payload, CancellationToken.None);
        List<ChatMessage> messages = created.Provider.GetMessages(restored);
        Assert.Equal("问题", messages[^1].Text);
    }

    [Fact(DisplayName = "失败请求把工具结果留在历史与恢复载荷中")]
    public async Task AFailedRequestKeepsTheToolResultInTheHistoryAndRestorePayload()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolSet tools = new([FakeFunction()], new ToolJson());
        IReadOnlyList<AIFunction> functions = tools.Build(recordWriter, [new ToolPath("GetLocalTime")], TestTime.Clock());
        FakeClient client = new(
            _ => Reply(new FunctionCallContent("call-1", "GetLocalTime")),
            _ => throw new InvalidOperationException("请求失败"));
        TestSession created = await CreateSession(client, recordWriter, functions);

        ErrorOr<Success> outcome = await created.Session.AskAsync("问题", CancellationToken.None);

        outcome.AssertErrorCode(LlmErrorCodes.Request);
        List<ChatMessage> messages = created.Provider.GetMessages(created.AgentSession);
        Assert.Equal(
            "call-1",
            Assert.Single(messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>()).CallId);

        LlmAgentSessionPayload payload = await created.Session.CreateRestoreDataAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("没有恢复载荷。");
        AgentSession restored = await AgentSessionCodec.RestoreAsync(created.Agent, payload, CancellationToken.None);
        List<ChatMessage> restoredMessages = created.Provider.GetMessages(restored);
        Assert.Equal(
            "call-1",
            Assert.Single(restoredMessages.SelectMany(message => message.Contents).OfType<FunctionResultContent>()).CallId);
    }

    [Fact(DisplayName = "空指令以空消息发送")]
    public async Task AnEmptyInstructionIsSentAsAnEmptyMessage()
    {
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client);

        ErrorOr<Success> outcome = await created.Session.AskAsync(string.Empty, CancellationToken.None);

        Assert.False(outcome.IsError);
        List<ChatMessage> messages = created.Provider.GetMessages(created.AgentSession);
        Assert.Equal(3, messages.Count);
        Assert.Equal(string.Empty, messages[1].Text);
    }

    [Fact(DisplayName = "用量累加请求上下文跟随最近报告")]
    public async Task UsageSumsRequestsAndContextFollowsTheLatestReport()
    {
        FakeClient client = new(
            _ => Reply("答一"),
            _ => UsageReply("先想", "答二"));
        TestSession created = await CreateSession(client);

        await created.Session.AskAsync("问一", CancellationToken.None);
        await created.Session.AskAsync("问二", CancellationToken.None);

        ExecutionUsage usage = created.Client.Usage;
        Assert.Equal(2, usage.RequestCount);
        Assert.Equal(1, usage.RequestsWithoutUsage);
        Assert.Equal(10, usage.Tokens.Input);
        Assert.Equal(5, usage.Tokens.Output);
        Assert.Equal(15, usage.Tokens.Total);
        Assert.Equal(10, usage.ContextTokens);
    }

    [Fact(DisplayName = "恢复的会话合并部分回复")]
    public async Task ARestoredSessionMergesThePartialReply()
    {
        FakeClient client = new(_ => Reply("半句"), _ => Reply("续写"));
        TestSession created = await CreateSession(client);
        await created.Session.AskAsync("问题", CancellationToken.None);

        LlmAgentSessionPayload payload = await created.Session.CreateRestoreDataAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("没有恢复载荷。");
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        (ChatClientAgent agent, InMemoryChatHistoryProvider provider, ExecutionChatClient executionClient) =
            CreateAgent(client, recordWriter, tools: null);
        AgentSession restored = await AgentSessionCodec.RestoreAsync(agent, payload, CancellationToken.None);
        Session session = new(agent, restored, provider, new History(), recordWriter, executionClient, restored: true);

        await session.AskAsync(null, CancellationToken.None);

        List<ChatMessage> messages = provider.GetMessages(restored);
        Assert.Equal(3, messages.Count);
        Assert.Equal("半句续写", messages[^1].Text);
    }

    [Fact(DisplayName = "会话可由新智能体恢复")]
    public async Task SessionCanBeRestoredByANewAgent()
    {
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client);
        LlmAgentSessionPayload captured = await AgentSessionCodec.CaptureAsync(
            created.Agent,
            created.AgentSession,
            "fake",
            CancellationToken.None);

        (ChatClientAgent agent, InMemoryChatHistoryProvider provider, _) =
            CreateAgent(client, TestRecordEntry.Create(), tools: null);
        AgentSession restored = await AgentSessionCodec.RestoreAsync(
            agent,
            AgentSessionCodec.Decode(AgentSessionCodec.Encode(captured)),
            CancellationToken.None);

        Assert.Equal("开始", Assert.Single(provider.GetMessages(restored)).Text);
    }

    [Fact(DisplayName = "对话读取返回已持久化的用户与助手文本")]
    public async Task ConversationReaderReturnsPersistedUserAndAssistantText()
    {
        FakeClient client = new(_ => Reply("回答"));
        TestSession created = await CreateSession(client);
        await created.Session.AskAsync("问题", CancellationToken.None);
        LlmAgentSessionPayload payload = await created.Session.CreateRestoreDataAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("没有恢复载荷。");

        ErrorOr<ExecutionConversation> read = await new ExecutionConversationReader()
            .ReadAsync(AgentSessionCodec.Encode(payload), CancellationToken.None);
        Assert.False(read.IsError);
        ExecutionConversation conversation = read.Value;

        Assert.Equal(
            [
                (ExecutionMessageRole.User, "开始"),
                (ExecutionMessageRole.User, "问题"),
                (ExecutionMessageRole.Assistant, "回答"),
            ],
            conversation.Messages.Select(message => (
                message.Role,
                string.Concat(message.Parts
                    .Where(part => part.Kind == ExecutionContentKind.Text)
                    .Select(part => part.Text)))));
    }

    [Fact(DisplayName = "对话读取保留推理与工具部分")]
    public async Task ConversationReaderKeepsReasoningAndToolParts()
    {
        FakeClient client = new(_ => UsageReply("先想", "再答"));
        TestSession created = await CreateSession(client);
        await created.Session.AskAsync("问题", CancellationToken.None);
        LlmAgentSessionPayload payload = await created.Session.CreateRestoreDataAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("没有恢复载荷。");

        ErrorOr<ExecutionConversation> read = await new ExecutionConversationReader()
            .ReadAsync(AgentSessionCodec.Encode(payload), CancellationToken.None);
        Assert.False(read.IsError);
        ExecutionConversation conversation = read.Value;

        Assert.Contains(
            conversation.Messages.SelectMany(message => message.Parts),
            part => part.Kind == ExecutionContentKind.Reasoning && part.Text == "先想");
        Assert.Contains(
            conversation.Messages.SelectMany(message => message.Parts),
            part => part.Kind == ExecutionContentKind.Text && part.Text == "再答");
    }

    [Fact(DisplayName = "对话读取拒绝未知格式")]
    public async Task ConversationReaderRejectsAnUnknownFormat()
    {
        ErrorOr<ExecutionConversation> conversation = await new ExecutionConversationReader()
            .ReadAsync(new ExecutionPayload("unknown", "{}"), CancellationToken.None);

        conversation.AssertErrorCode(LlmErrorCodes.Conversation);
    }

    private static async Task<TestSession> CreateSession(
        FakeClient client,
        TestRecordEntry? recordWriter = null,
        IReadOnlyList<AIFunction>? tools = null)
    {
        TestRecordEntry target = recordWriter ?? TestRecordEntry.Create();
        (ChatClientAgent agent, InMemoryChatHistoryProvider provider, ExecutionChatClient executionClient) =
            CreateAgent(client, target, tools);
        AgentSession agentSession = await agent.CreateSessionAsync();
        provider.SetMessages(agentSession, [new ChatMessage(ChatRole.User, "开始")]);

        return new TestSession(
            new Session(agent, agentSession, provider, new History(), target, executionClient, restored: false),
            agent,
            agentSession,
            provider,
            executionClient,
            client);
    }

    private static (ChatClientAgent Agent, InMemoryChatHistoryProvider Provider, ExecutionChatClient Client) CreateAgent(
        FakeClient client,
        TestRecordEntry recordWriter,
        IReadOnlyList<AIFunction>? tools)
    {
        InMemoryChatHistoryProvider provider = new(new InMemoryChatHistoryProviderOptions());
        ExecutionChatClient executionClient = new(client, recordWriter);
        ChatClientAgent agent = SessionFactory.CreateAgent(
            executionClient,
            provider,
            systemPrompt: null,
            functions: tools ?? []);

        return (agent, provider, executionClient);
    }

    private static ChatResponse Reply(string text) =>
        new(new ChatMessage(ChatRole.Assistant, text));

    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    private static ChatResponse UsageReply(string reasoning, string text) =>
        new(new ChatMessage(
            ChatRole.Assistant,
            [new TextReasoningContent(reasoning), new TextContent(text)]))
        {
            Usage = new UsageDetails
            {
                InputTokenCount = 10,
                OutputTokenCount = 5,
                TotalTokenCount = 15,
            },
        };

    private sealed record TestSession(
        Session Session,
        ChatClientAgent Agent,
        AgentSession AgentSession,
        InMemoryChatHistoryProvider Provider,
        ExecutionChatClient Client,
        FakeClient RawClient);

    private sealed class History : ISessionHistory
    {
        public ModelName? Model => ModelName.Create("fake").Value;

        public string? SystemPrompt => null;

        public void LayOut(List<ChatMessage> messages)
        {
        }
    }

    private sealed class FakeClient(params Func<IReadOnlyList<ChatMessage>, ChatResponse>[] replies) : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, ChatResponse>> _replies = new(replies);

        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<ChatMessage> snapshot = [.. messages];
            Requests.Add(snapshot);

            return Task.FromResult(_replies.Count > 0
                ? _replies.Dequeue()(snapshot)
                : new ChatResponse());
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            ChatResponse response = await GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
            foreach (ChatResponseUpdate update in response.ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private static ToolFunction FakeFunction() =>
        ToolFunction.Bind(
            new ToolDefinition(new ToolPath("GetLocalTime"), "测试工具", ToolInputSchema.Empty)
            {
                ReturnSchema = ToolReturnSchema.Empty,
            },
            Fail);

    private static ErrorOr<ToolPayload> Fail() =>
        throw new InvalidOperationException("坏了");

    private sealed class ToolJson : IToolJson
    {
        public string Describe(AIFunctionArguments arguments) => string.Empty;
    }
}
