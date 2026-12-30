using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Execution;

/// <summary>执行期工具资源的生命周期：会话成功创建后由会话释放，准备失败与恢复失败也不泄漏连接，执行取消时同样释放。</summary>
public sealed class LlmExecutionRunnerLifecycleTests
{
    [Fact(DisplayName = "会话释放时释放工具准备持有的资源")]
    public async Task SessionDisposalReleasesTheToolProvision()
    {
        StubResource resource = new();
        SessionFactory factory = Factory(new ToolFactory(new ToolProvision([], []) { Disposal = resource }));

        ErrorOr<IConversation> created = await factory.ForExecutionAsync(
            TestRecordEntry.Create(),
            Parameters(),
            null,
            null,
            TestContext.Current.CancellationToken);

        Assert.False(created.IsError);
        IConversation session = created.Value;
        await session.DisposeAsync();
        await session.DisposeAsync();

        Assert.Equal(1, resource.DisposeCount);
    }

    [Fact(DisplayName = "工具准备抛异常时向上传播且不泄漏资源")]
    public async Task ThrowingToolFactoryPropagatesAndDisposesNothing()
    {
        SessionFactory factory = Factory(new ThrowingToolFactory());

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await factory.ForExecutionAsync(
                TestRecordEntry.Create(),
                Parameters(),
                null,
                null,
                TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "执行取消时运行器仍释放会话资源")]
    public async Task CancelledExecutionReleasesTheConversation()
    {
        StubResource resource = new();
        SessionFactory sessions = Factory(new ToolFactory(new ToolProvision([], []) { Disposal = resource }));
        LlmExecutionRunner runner = new(sessions, TestRecordEntry.Create(), Parameters());
        using CancellationTokenSource canceled = new();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await runner.ExecuteAsync(canceled.Token));

        Assert.Equal(1, resource.DisposeCount);
    }

    [Fact(DisplayName = "工具准备失败时执行失败且不建立会话")]
    public async Task FailedToolProvisionFailsExecution()
    {
        SessionFactory sessions = Factory(new ToolFactory(Error.Failure("Stub.Mcp", "连不上")));
        LlmExecutionRunner runner = new(sessions, TestRecordEntry.Create(), Parameters());

        ErrorOr<ExecutionOutput> outcome = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        outcome.AssertErrorCode("Stub.Mcp");
    }

    private static SessionFactory Factory(IToolFactory tools) =>
        new(new Access(), tools, new ToolJson(), TestTime.Clock());

    private static LlmExecutionParameters Parameters() =>
        new(
            "干活",
            [],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>(),
            "fake");

    private sealed class StubResource : IAsyncDisposable
    {
        public int DisposeCount { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ToolFactory : IToolFactory
    {
        private readonly ErrorOr<ToolProvision> _provision;

        public ToolFactory(ToolProvision provision) => _provision = provision;

        public ToolFactory(Error error) => _provision = error;

        public ValueTask<ErrorOr<ToolProvision>> CreateAsync(
            IExecutionRequestEntry requests,
            LlmExecutionParameters parameters,
            CancellationToken cancellationToken = default) => ValueTask.FromResult(_provision);
    }

    private sealed class ThrowingToolFactory : IToolFactory
    {
        public ValueTask<ErrorOr<ToolProvision>> CreateAsync(
            IExecutionRequestEntry requests,
            LlmExecutionParameters parameters,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("工厂失败");
    }

    private sealed class Access : IModelAccess
    {
        public ErrorOr<ModelConnection> Connect(ModelName model) =>
            ModelConnection.Create(
                ModelDefinition.Create(
                    model,
                    ProviderName.Create("test").Value,
                    ProviderModelName.Create("fake").Value),
                ProviderDefinition.Create(
                    ProviderName.Create("test").Value,
                    ProviderEndpoint.Create("https://example.invalid/v1").Value,
                    ApiKey.Create("key").Value));

        public ErrorOr<Success> Check(ModelName model) => Result.Success;
    }

    private sealed class ToolJson : IToolJson
    {
        public string Describe(AIFunctionArguments arguments) => string.Empty;
    }
}
