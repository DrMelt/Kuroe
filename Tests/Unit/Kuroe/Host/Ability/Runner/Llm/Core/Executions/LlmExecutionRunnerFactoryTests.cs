using System.Text.Json;
using ApiHub.Shared.Models;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tools;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Executions;

/// <summary>Llm 恢复准备：无法完成的执行不允许恢复，负载格式与模型在准备阶段校验。</summary>
public sealed class LlmExecutionRunnerFactoryTests
{
    [Fact(DisplayName = "准备拒绝报告无法完成的执行")]
    public void PrepareRejectsAnExecutionThatReportedCannotComplete()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        ExecutionRestoreContext context = Context(new ExecutionContract(CannotComplete: new CannotCompleteReport("缺少资料")));

        Assert.True(factory.Prepare(context).IsError);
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

        Assert.True(factory.Prepare(context).IsError);
    }

    [Fact(DisplayName = "准备拒绝未知负载格式")]
    public void PrepareRejectsAnUnknownPayloadFormat()
    {
        LlmExecutionRunnerFactory factory = new(Factory());
        ExecutionRestoreContext context = Context(ExecutionContract.Empty, format: "llm.session.v2");

        Assert.True(factory.Prepare(context).IsError);
    }

    private static SessionFactory Factory() =>
        new(new ModelAccess(), new ToolFactory(), new ToolJson(), TimeProvider.System);

    private static ExecutionRestoreContext Context(
        ExecutionContract contract,
        string model = "fake",
        string format = AgentSessionCodec.Format)
    {
        JsonElement empty = JsonSerializer.SerializeToElement(new { });
        ExecutionRestoreState payload = format == AgentSessionCodec.Format
            ? AgentSessionCodec.Encode(new LlmAgentSessionPayload(model, empty))
            : new ExecutionRestoreState(format, "{}");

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
            Error.Validation("Model.Missing", "模型不存在。");

        public ErrorOr<Success> Check(ModelName model) => Result.Success;
    }

    private sealed class ToolFactory : IToolFactory
    {
        public IReadOnlyList<ToolFunction> Create(
            IExecutionRequestEntry requests,
            LlmExecutionParameters parameters) => [];
    }

    private sealed class ToolJson : IToolJson
    {
        public string Describe(AIFunctionArguments arguments) => string.Empty;
    }

}
