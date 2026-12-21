using ErrorOr;
using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using ExecutableNode = Kuroe.Flow.Graph.Contract.StaticGraph.ExecutableNode;
using RuntimeExecution = Kuroe.Flow.Control.Runtime.GraphExecution;

namespace Kuroe.Flow.Control.Tests.Runtime.Node;

/// <summary>执行节点的发布只取已产出端口：未产出的输出端口不补 false 触发，已产出端口按执行结果给出触发与内容。</summary>
public sealed class RuntimeExecutablePublicationTests
{
    private static readonly PortName Conclusion = new("结论");
    private static readonly PortName Arranged = new("固定");

    [Fact(DisplayName = "执行结果是端口子集时未产出端口没有触发位")]
    public async Task APortAbsentFromTheOutputHasNoTrigger()
    {
        (RuntimeExecutable node, RuntimeExecution execution) = Node();
        await SubmitAsync(execution, fires: false);

        node.Publish(execution);

        Publication publication = Publication(node);
        Assert.Equal([Conclusion], publication.Triggers.Keys);
        Assert.False(publication.Fires(Conclusion));
        Assert.Empty(publication.Output(Arranged));
    }

    [Fact(DisplayName = "已产出端口按执行结果给出触发与内容")]
    public async Task AProducedPortGivesItsTriggerAndContent()
    {
        (RuntimeExecutable node, RuntimeExecution execution) = Node();
        await SubmitAsync(execution, fires: true);

        node.Publish(execution);

        Publication publication = Publication(node);
        Assert.Equal([Conclusion], publication.Triggers.Keys);
        Assert.True(publication.Fires(Conclusion));
        Assert.Equal("内容", publication.Text(Conclusion));
    }

    private static Publication Publication(RuntimeExecutable node) =>
        node.Progress.Publication ?? throw new InvalidOperationException("节点没有已发布产出。");

    private static (RuntimeExecutable Node, RuntimeExecution Exec) Node()
    {
        ExecutableNode executable = new()
        {
            Path = NodePath.Of("节点"),
            Type = TestNodeTypes.Executable,
            Spec = new ExecutableSpec(),
            Inputs = [],
            Outputs =
            [
                new Port(Conclusion, PortTypes.Text, mode: PortMode.Trigger),
                new Port(Arranged, PortTypes.Text, mode: PortMode.Constant, value: "固定值"),
            ],
            MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
        };
        GraphExecutionInput input = new()
        {
            Task = new TaskId(1),
            Node = executable.Path,
            Type = executable.Type,
            OutputPorts = executable.SubmittablePorts,
        };
        Kernel.Execution.ExecutionRuntime runtime = new(new Kernel.Execution.ExecutionDispatcher(), TestTime.Clock());
        Kernel.Execution.Contract.State.IExecution unit = runtime.Create(
            new Kernel.Execution.Contract.Identity.ExecutionId(1),
            RuntimeExecution.BuildRequest(input, TestNodeCapabilities.Build()));
        ((IProcessRecordAttachable)unit).AttachRecordWriter(new NullRecordWriter());
        RuntimeExecution execution = new(input, unit, 0, TestNodeCapabilities.Build());

        return (new RuntimeExecutable(executable, TestTime.Clock()), execution);
    }

    private static Task<ErrorOr<Success>> SubmitAsync(RuntimeExecution execution, bool fires) =>
        new Kernel.Execution.ExecutionRuntime(new Kernel.Execution.ExecutionDispatcher(), TestTime.Clock())
            .RunAsync(
                execution.Unit,
                new ExecutionInvocation(
                    execution.Request.Step,
                    execution.Request.Executor,
                    new SubmittingFactory(
                        [new ExecutionOutputValue(new ExecutionPortName(Conclusion.Value), "内容", fires)]),
                    EmptyExecutionParameters.Instance));

    private sealed class SubmittingFactory(IReadOnlyList<ExecutionOutputValue> values) : IExecutionRunnerFactory
    {
        public IExecutionRunner Create(
            IExecutionParameters parameters,
            IExecutionRequestEntry requests) =>
            new Runner(requests, values);

        private sealed class Runner(
            IExecutionRequestEntry requests,
            IReadOnlyList<ExecutionOutputValue> values) : IExecutionRunner
        {


            public ExecutorIdentity Executor => requests.Request.Executor;

            public ExecutionData Data => ExecutionData.Initial;

            public event Action? DataChanged
            {
                add => _ = value;
                remove => _ = value;
            }

            public Task<ErrorOr<ExecutionOutput>> ExecuteAsync(CancellationToken cancellationToken)
            {
                ErrorOr<ExecutionStatus> submitted = requests.SubmitOutputs(values);

                return Task.FromResult<ErrorOr<ExecutionOutput>>(
                    submitted.IsError
                        ? submitted.ErrorsOrEmptyList
                        : ExecutionOutput.FromPorts([]));
            }
        }
    }
}