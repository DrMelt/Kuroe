using System.Text.Json;
using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Execution;

/// <summary>Llm 恢复准备：无法完成的执行不允许恢复，负载格式与模型在准备阶段校验。</summary>
public sealed class LlmExecutionRunnerFactoryTests
{
    [Fact(DisplayName = "准备拒绝报告无法完成的执行")]
    public void PrepareRejectsAnExecutionThatReportedCannotComplete()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        ExecutionRestoreContext context = Context(new ExecutionContract(CannotComplete: new CannotCompleteReport("缺少资料")));

        factory.Prepare(context).AssertErrorCode(LlmErrorCodes.Restore);
    }

    [Fact(DisplayName = "准备接受可读取的会话负载")]
    public void PrepareAcceptsAReadableSessionPayload()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        ExecutionRestoreContext context = Context(ExecutionContract.Empty);

        Assert.False(factory.Prepare(context).IsError);
    }

    [Fact(DisplayName = "准备拒绝来自其他模型的负载")]
    public void PrepareRejectsAPayloadFromAnotherModel()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        ExecutionRestoreContext context = Context(ExecutionContract.Empty, model: "other");

        factory.Prepare(context).AssertErrorCode(LlmErrorCodes.Restore);
    }

    [Fact(DisplayName = "从执行数据按 Llm 格式取恢复载荷")]
    public void RestorePayloadFindsTheLlmSessionPayload()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        JsonElement empty = JsonSerializer.SerializeToElement(new { });
        ExecutionPayload session = AgentSessionCodec.Encode(new LlmAgentSessionPayload("fake", empty));
        ExecutionData data = ExecutionData.Of(
            new ExecutionPayload("other.format.v1", "{}"),
            session);

        Assert.Equal(session, factory.RestorePayload(data));
        Assert.Null(factory.RestorePayload(ExecutionData.Of(new ExecutionPayload("other.format.v1", "{}"))));
        Assert.Null(factory.RestorePayload(ExecutionData.Empty));
    }

    [Fact(DisplayName = "准备拒绝未知负载格式")]
    public void PrepareRejectsAnUnknownPayloadFormat()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        ExecutionRestoreContext context = Context(ExecutionContract.Empty, format: "llm.session.v2");

        factory.Prepare(context).AssertErrorCode(LlmErrorCodes.Restore);
    }

    private static SessionFactory Factory() =>
        new(new ModelAccess(), new ToolFactory(), new ToolJson(), TestTime.Clock());

    private static ExecutionRestoreContext Context(
        ExecutionContract contract,
        string model = "fake",
        string format = AgentSessionCodec.Format)
    {
        JsonElement empty = JsonSerializer.SerializeToElement(new { });
        ExecutionPayload payload = format == AgentSessionCodec.Format
            ? AgentSessionCodec.Encode(new LlmAgentSessionPayload(model, empty))
            : new ExecutionPayload(format, "{}");

        ExecutionRequest request = new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("实施"),
            LlmExecutionReports.Executor,
            [],
            [],
            []);
        ExecutionInvocation target = new(
            new ExecutionStepId("实施"),
            LlmExecutionReports.Executor,
            new LlmExecutionRunnerFactory(Factory()),
            new LlmExecutionParameters(null, [], [], new Dictionary<string, IReadOnlyDictionary<string, string>>(), "fake"));

        return new ExecutionRestoreContext(
            new ExecutionId(1),
            request,
            target,
            payload,
            contract);
    }

    private sealed class ModelAccess : IModelAccess
    {
        public ErrorOr<ModelConnection> Connect(ModelName model) =>
            Error.Validation("Stub.ModelMissing", "模型不存在。");

        public ErrorOr<Success> Check(ModelName model) => Result.Success;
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

}
