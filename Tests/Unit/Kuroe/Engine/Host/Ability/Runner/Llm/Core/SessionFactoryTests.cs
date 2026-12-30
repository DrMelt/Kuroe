using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>会话装配：模型缺失与接入错误在建立会话前给出，工具调用包住历史持久化。</summary>
public sealed class SessionFactoryTests
{
    /// <summary>替身模型接入的拒绝码，只由本用例组的替身给出。</summary>
    private const string MissingModelCode = "Stub.ModelMissing";

    [Fact(DisplayName = "为执行创建时报告缺少模型")]
    public async Task ForExecutionReportsAMissingModel()
    {
        using SessionFactory factory = new(new Access(), new ToolFactory(), new ToolJson(), TestTime.Clock());

        ErrorOr<IConversation> created = await factory.ForExecutionAsync(
            new Entry(Request()),
            Parameters(null),
            null,
            null,
            CancellationToken.None);

        created.AssertErrorCode(ModelErrorCodes.NotSelected);
    }

    [Fact(DisplayName = "为执行创建时报告访问错误")]
    public async Task ForExecutionReportsTheAccessError()
    {
        using SessionFactory factory = new(new Access(), new ToolFactory(), new ToolJson(), TestTime.Clock());

        ErrorOr<IConversation> created = await factory.ForExecutionAsync(
            new Entry(Request()),
            Parameters("fake"),
            null,
            null,
            CancellationToken.None);

        created.AssertErrorCode(MissingModelCode);
    }

    [Fact(DisplayName = "函数调用包装保存历史的客户端")]
    public void FunctionInvocationWrapsTheHistoryPersistingClient()
    {
        InMemoryChatHistoryProvider provider = new(new InMemoryChatHistoryProviderOptions());
        ChatClientAgent agent = SessionFactory.CreateAgent(
            new ExecutionChatClient(new StubClient(), TestRecordEntry.Create()),
            provider,
            systemPrompt: null,
            functions: []);

        Assert.IsType<FunctionInvokingChatClient>(agent.ChatClient);
        Assert.NotNull(agent.ChatClient.GetService<PerServiceCallChatHistoryPersistingChatClient>());
    }

    [Fact(DisplayName = "恢复未回填工具调用的上下文")]
    public async Task RestoreAcceptsAContextWithAPendingToolCall()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        InMemoryChatHistoryProvider provider = new(new InMemoryChatHistoryProviderOptions());
        ChatClientAgent agent = SessionFactory.CreateAgent(
            new ExecutionChatClient(new StubClient(), recordWriter),
            provider,
            systemPrompt: null,
            functions: []);
        AgentSession session = await agent.CreateSessionAsync(TestContext.Current.CancellationToken);
        provider.SetMessages(session, [
            new ChatMessage(ChatRole.User, "开始"),
            new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call-1", "missing")]),
        ]);
        LlmAgentSessionPayload payload = await AgentSessionCodec.CaptureAsync(
            agent,
            session,
            "fake",
            CancellationToken.None);

        using SessionFactory factory = new(new AvailableAccess(), new ToolFactory(), new ToolJson(), TestTime.Clock());

        ErrorOr<IConversation> created = await factory.ForExecutionAsync(
            new Entry(Request()),
            Parameters("fake"),
            payload,
            null,
            CancellationToken.None);

        Assert.False(created.IsError);
    }

    private static ExecutionRequest Request() => new(
        new ExecutionOwnerId("1"),
        new ExecutionStepId("实施"),
        LlmExecutionReports.Executor,
        [],
        [],
        []);

    private static LlmExecutionParameters Parameters(string? model) =>
        new(null, [], [], new Dictionary<string, IReadOnlyDictionary<string, string>>(), model);

    private sealed class Access : IModelAccess
    {
        public ErrorOr<ModelConnection> Connect(ModelName model) =>
            Error.Validation(MissingModelCode, "模型不存在。");

        public ErrorOr<Success> Check(ModelName model) => Result.Success;
    }

    private sealed class AvailableAccess : IModelAccess
    {
        public ErrorOr<ModelConnection> Connect(ModelName model) =>
            model.Value == "fake"
                ? ModelConnection.Create(
                    ModelDefinition.Create(
                        model,
                        ProviderName.Create("test").Value,
                        ProviderModelName.Create("fake").Value),
                    ProviderDefinition.Create(
                        ProviderName.Create("test").Value,
                        ProviderEndpoint.Create("https://example.invalid/v1").Value,
                        ApiKey.Create("key").Value))
                : Error.Validation(MissingModelCode, "模型不存在。");

        public ErrorOr<Success> Check(ModelName model) => Result.Success;
    }

    private sealed class Entry(ExecutionRequest request) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => request;

        public ExecutionStatus ReadStatus() => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }

    private sealed class ToolFactory : IToolFactory
    {
        public ValueTask<ErrorOr<ToolProvision>> CreateAsync(
            IExecutionRequestEntry requests,
            LlmExecutionParameters parameters,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<ErrorOr<ToolProvision>>(new ToolProvision([], []));
    }

    private sealed class ToolJson : IToolJson
    {
        public string Describe(AIFunctionArguments arguments) => string.Empty;
    }

    private sealed class StubClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse());

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
