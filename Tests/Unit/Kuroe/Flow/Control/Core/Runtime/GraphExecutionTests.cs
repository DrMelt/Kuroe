using ErrorOr;
using Kuroe.Flow.Control.Runtime;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Ports;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;
using Kuroe.Kernel.Execution.Shared.State;

namespace Kuroe.Flow.Control.Tests.Runtime;

/// <summary>执行的过程记录与过程事件：附加读取视图、播发、进度与收口后停止。</summary>
public sealed class GraphExecutionTests
{
    /// <summary>测试用的执行核，派发器不启动后台任务。</summary>
    private static Kernel.Execution.ExecutionRuntime Runtime() =>
        new(new Kernel.Execution.ExecutionDispatcher(), TimeProvider.System);

    [Fact(DisplayName = "没有过程记录的快照没有条目")]
    public void Snapshot_without_journal_has_no_entries()
    {
        GraphExecution execution = NewExecution();

        GraphExecutionSnapshot snapshot = execution.Snapshot();

        Assert.Equal(ExecutionState.Queued, snapshot.State);
        Assert.Empty(snapshot.Journal);
        Assert.False(snapshot.HasRestoreData);
    }

    [Fact(DisplayName = "请求携带必填输出端口与说明")]
    public void Request_carries_required_output_port_and_description()
    {
        GraphExecutionInput input = Input() with
        {
            OutputPorts =
            [
                new Port(
                    new PortName("结论"),
                    PortTypes.Text,
                    description: "结论文本"),
            ],
        };

        ExecutionRequest request = GraphExecution.BuildRequest(input);
        ExecutionOutputPort port = Assert.Single(request.OutputPorts);

        Assert.Equal("结论", port.Name.Value);
        Assert.True(port.Required);
        Assert.Equal("结论文本", port.Description);
    }

    [Fact(DisplayName = "请求携带输入端口说明")]
    public void Request_carries_input_port_description()
    {
        GraphExecutionInput input = Input() with
        {
            InputPorts =
            [
                new InputPort(
                    new PortName("目标"),
                    description: "本次目标"),
            ],
        };

        ExecutionRequest request = GraphExecution.BuildRequest(input);
        ExecutionInputPort port = Assert.Single(request.InputPorts);

        Assert.Equal("目标", port.Name.Value);
        Assert.Equal("本次目标", port.Description);
    }

    [Fact(DisplayName = "契约与最终产出都取自输出状态派生属性")]
    public async Task Contract_and_output_come_from_the_output_state()
    {
        PortName conclusion = new("结论");
        GraphExecutionInput input = Input() with
        {
            OutputPorts = [new Port(conclusion, PortTypes.Text)],
        };
        GraphExecution execution = NewExecution(input);

        await RunAsync(execution, [new ExecutionOutputValue(new ExecutionPortName(conclusion.Value), "内容")]);

        Assert.Equal(ExecutionState.Succeeded, execution.State);
        IReadOnlyDictionary<PortName, PortValue> ports =
            execution.Contract.Ports ?? throw new InvalidOperationException("契约应给出已交回端口。");
        Assert.Equal("内容", ports[conclusion].Text);
        Assert.Equal(
            [conclusion],
            execution.Output?.Values.Select(value => new PortName(value.Port.Value)) ?? []);
    }

    [Fact(DisplayName = "未收口的执行既没有最终产出也没有契约端口")]
    public void An_unsettled_execution_has_no_output_and_no_contract_ports()
    {
        PortName conclusion = new("结论");
        GraphExecutionInput input = Input() with
        {
            OutputPorts = [new Port(conclusion, PortTypes.Text)],
        };
        GraphExecution execution = NewExecution(input);

        Assert.Null(execution.Output);
        Assert.Null(execution.Contract.Ports);
        Assert.Null(execution.Contract.CannotComplete);
    }

    private static Task<ErrorOr<Success>> RunAsync(
        GraphExecution execution,
        IReadOnlyList<ExecutionOutputValue> values) =>
        Runtime().RunAsync(
            execution.Unit,
            new ExecutionInvocation(
                execution.Request.Step,
                new SubmittingFactory(values),
                EmptyExecutionParameters.Instance));

    private sealed class SubmittingFactory(IReadOnlyList<ExecutionOutputValue> values)
        : IExecutionRunnerFactory
    {
        public IExecutionRunner Create(
            IExecutionParameters parameters,
            IExecutionRequestEntry requests) =>
            new SubmittingRunner(requests, values);

        private sealed class SubmittingRunner(
            IExecutionRequestEntry requests,
            IReadOnlyList<ExecutionOutputValue> values) : IExecutionRunner
        {
            public IProcessJournal Journal { get; } = new ExecutionJournal(TimeProvider.System);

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

    private static GraphExecution NewExecution() => NewExecution(Input());

    private static GraphExecution NewExecution(GraphExecutionInput input)
    {
        ExecutionRequest request = GraphExecution.BuildRequest(input);
        IExecution unit = Runtime().Create(
            new Kernel.Execution.Shared.Identity.ExecutionId(1),
            request);

        return new GraphExecution(input, unit, 0, TestNodeCapabilities.Build());
    }

    private static GraphExecutionInput Input() => new()
    {
        Task = new TaskId(1),
        Node = NodePath.Of("实施"),
        Type = TestNodeTypes.Executable,
    };
}