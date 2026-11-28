using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Host.FlowIntegration.Maf.Tests;

/// <summary>MAF 等待型节点的输出投影：输入回答与审批停驻输入成为步骤产出。</summary>
public sealed class MafOutputProjectionTests
{
    private static readonly PortName Answer = new("回答");
    private static readonly PortName Plan = new("计划");

    [Fact(DisplayName = "输入回答投影为文本输出")]
    public void Input_answer_becomes_text_output()
    {
        MafStep step = Step(Answer);
        ExecutionSnapshot snapshot = Snapshot(ExecutionOutput.FromContent("回答内容"));

        IReadOnlyList<MafStepOutput> outputs =
            new MafInputOutputProjection().Project(step, [], snapshot, []);

        Assert.Equal("回答内容", Assert.Single(outputs).Text);
    }

    [Fact(DisplayName = "空回答投影为空产出")]
    public void Empty_answer_projects_no_output()
    {
        MafStep step = Step(Answer);
        ExecutionSnapshot snapshot = Snapshot(ExecutionOutput.FromContent(string.Empty));

        IReadOnlyList<MafStepOutput> outputs =
            new MafInputOutputProjection().Project(step, [], snapshot, []);

        Assert.Empty(outputs);
    }

    [Fact(DisplayName = "审批停驻输入投影为同名输出")]
    public void Approval_input_becomes_same_name_output()
    {
        MafStep step = Step(Plan);
        MafStepInput input = new(
            Plan,
            ExecutionPortKind.Text,
            ExecutionPortRole.Content,
            Required: true,
            DefaultText: null,
            Source: "开始",
            SourceKey: null,
            "计划内容",
            UpstreamNode: null);
        ExecutionSnapshot snapshot = Snapshot(ExecutionOutput.FromPorts([]));

        IReadOnlyList<MafStepOutput> outputs =
            new MafApprovalOutputProjection().Project(step, [input], snapshot, []);

        Assert.Equal("计划内容", Assert.Single(outputs).Text);
    }

    private static MafStep Step(PortName port) =>
        new(new MafNodeId("步骤"), "步骤", [port], new DummyInvocationFactory(), MafUpstreamInputs.Instance)
        {
            OutputPlan = [new MafOutputPort(port, ExecutionPortKind.Text)],
        };

    private static ExecutionSnapshot Snapshot(ExecutionOutput output) =>
        new(
            new ExecutionId(1),
            new ExecutionRequest(
                new ExecutionOwnerId("1"),
                new ExecutionStepId("步骤"),
                [],
                [],
                new Dictionary<ExecutionPortName, string>(),
                []),
            ExecutionState.Succeeded,
            string.Empty,
            DateTimeOffset.UnixEpoch,
            null,
            DateTimeOffset.UnixEpoch,
            [],
            [],
            new ExecutionUsage(0, 0, new TokenUsage(0, 0, 0, 0, 0)),
            null,
            ExecutionContract.Empty,
            output,
            null);

    private sealed class DummyInvocationFactory : IMafStepInvocationFactory
    {
        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId step,
            string model,
            ExecutionParameterContext context) =>
            [Error.Failure("Test.Invocation", "测试不建立执行装配。")];
    }
}