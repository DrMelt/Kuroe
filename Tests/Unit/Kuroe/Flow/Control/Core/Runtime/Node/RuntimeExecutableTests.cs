using ErrorOr;
using RuntimeExecution = Kuroe.Flow.Control.Runtime.GraphExecution;
using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using ExecutableNode = Kuroe.Flow.Graph.Contract.StaticGraph.ExecutableNode;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Flow.Control.Tests.Runtime.Node;

/// <summary>执行节点的发布状态：直接构造节点、执行与端口值，断言触发位与缺口，不启动任务。</summary>
public sealed class RuntimeExecutableTests
{
    private static readonly PortName Conclusion = new("结论");

    [Fact(DisplayName = "发布的 false 触发使端口静默")]
    public async Task PublishedFalseTriggerSilencesThePort()
    {
        (RuntimeExecutable node, RuntimeExecution execution) = Node();
        await SubmitAsync(execution, Values(new PortValue("内容", false)));

        Assert.True(node.Triggers(Conclusion));

        node.Publish(execution);

        Assert.False(node.Triggers(Conclusion));
    }

    [Fact(DisplayName = "发布的 true 触发使端口发布")]
    public async Task PublishedTrueTriggerFiresThePort()
    {
        (RuntimeExecutable node, RuntimeExecution execution) = Node();
        await SubmitAsync(execution, Values(new PortValue("内容", true)));
        node.Publish(execution);

        Assert.True(node.Triggers(Conclusion));
    }



    [Fact(DisplayName = "失效移除已发布的触发值")]
    public async Task InvalidateRemovesThePublishedTriggerValue()
    {
        (RuntimeExecutable node, RuntimeExecution execution) = Node();
        await SubmitAsync(execution, Values(new PortValue("内容", false)));
        node.Publish(execution);
        Assert.False(node.Triggers(Conclusion));

        node.Invalidate();

        Assert.True(node.Triggers(Conclusion));
    }

    private static (RuntimeExecutable Node, RuntimeExecution Exec) Node()
    {
        ExecutableNode executable = new()
        {
            Path = NodePath.Of("节点"),
            Type = TestNodeTypes.Executable,
            Spec = new ExecutableSpec(),
            Inputs = [],
            Outputs = [new Port(Conclusion, PortTypes.Text, mode: PortMode.Trigger)],
            MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
        };
        GraphExecutionInput input = new()
        {
            Task = new TaskId(1),
            Node = executable.Path,
            Type = executable.Type,
            OutputPorts = executable.Outputs,
        };
        Kernel.Execution.ExecutionRuntime runtime = new(new Kernel.Execution.ExecutionDispatcher(), TimeProvider.System);
        Kernel.Execution.Contract.State.IExecution unit = runtime.Create(
            new Kernel.Execution.Contract.Identity.ExecutionId(1),
            RuntimeExecution.BuildRequest(input, TestNodeCapabilities.Build()));
        ((IProcessRecordAttachable)unit).AttachRecordWriter(new NullRecordWriter());
        RuntimeExecution execution = new(input, unit, 0, TestNodeCapabilities.Build());

        return (new RuntimeExecutable(executable, TimeProvider.System), execution);
    }

    private static Task<ErrorOr<Success>> SubmitAsync(
        RuntimeExecution execution,
        Dictionary<PortName, PortValue> values) =>
        new Kernel.Execution.ExecutionRuntime(new Kernel.Execution.ExecutionDispatcher(), TimeProvider.System)
            .RunAsync(
                execution.Unit,
                new ExecutionInvocation(
                    execution.Request.Step,
                    TestNodeCapabilities.Executor,
                    new SubmittingFactory(ToNeutralOutputs(values)),
                    EmptyExecutionParameters.Instance));

    private static Dictionary<PortName, PortValue> Values(PortValue value) =>
        new() { [Conclusion] = value };

    private static IReadOnlyList<ExecutionOutputValue> ToNeutralOutputs(
        IReadOnlyDictionary<PortName, PortValue> values) =>
        [
            .. values.Select(pair => new ExecutionOutputValue(
                new ExecutionPortName(pair.Key.Value),
                pair.Value.Text,
                pair.Value.Fires)),
        ];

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
            private readonly ExecutionReportSource _report = new(TestNodeCapabilities.Executor);

            public ExecutionReport Report => _report.Report;

            public event Action? ReportChanged
            {
                add => _report.ReportChanged += value;
                remove => _report.ReportChanged -= value;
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
