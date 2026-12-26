using ErrorOr;
using Kuroe.Flow.Control.Runtime;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Control.Tests.Runtime;

/// <summary>执行的过程记录与过程事件：附加读取视图、播发、进度与收口后停止。</summary>
public sealed class GraphExecutionTests
{
    /// <summary>测试用的执行核，派发器不启动后台任务。</summary>
    private static Kernel.Execution.ExecutionRuntime Runtime() =>
        new(new Kernel.Execution.ExecutionDispatcher(), TestTime.Clock());

    [Fact(DisplayName = "没有过程记录的快照没有条目")]
    public void SnapshotWithoutRecordWriterHasNoEntries()
    {
        GraphExecution execution = NewExecution();

        GraphExecutionSnapshot snapshot = execution.Snapshot();

        Assert.Equal(ExecutionState.Queued, snapshot.State);
        Assert.True(snapshot.Data is null or { IsEmpty: true });
    }

    [Fact(DisplayName = "请求携带必填输出端口与说明")]
    public void RequestCarriesRequiredOutputPortAndDescription()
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

        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());
        ExecutionOutputPort port = Assert.Single(request.OutputPorts);

        Assert.Equal("结论", port.Name.Value);
        Assert.True(port.Required);
        Assert.Equal("结论文本", port.Description);
    }

    [Fact(DisplayName = "请求携带输入端口说明")]
    public void RequestCarriesInputPortDescription()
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

        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());
        ExecutionInputPort port = Assert.Single(request.InputPorts);

        Assert.Equal("目标", port.Name.Value);
        Assert.Equal("本次目标", port.Description);
    }

    [Fact(DisplayName = "自定义端口类型按语义映射为执行端口种类")]
    public void CustomPortTypesMapToExecutionPortKindsBySemantics()
    {
        PortType context = PortType.Create("Trace", PortSemantics.Context, PortMode.Plain, PortMode.Plain);
        PortType signal = PortType.Create("Tick", PortSemantics.Signal, PortMode.Plain, PortMode.Plain);
        GraphExecutionInput input = Input() with
        {
            InputPorts = [new InputPort(new PortName("上下文"), context)],
            OutputPorts = [new Port(new PortName("完成"), signal)],
        };

        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());

        Assert.Equal(ExecutionPortKind.Context, Assert.Single(request.InputPorts).Kind);
        Assert.Equal(ExecutionPortKind.Signal, Assert.Single(request.OutputPorts).Kind);
    }

    [Fact(DisplayName = "恢复的执行器身份与执行数据取自执行记录")]
    public void RestoreTakesTheExecutorAndTheDataFromTheRecord()
    {
        RecordingGateway gateway = new();
        ExecutionPayload report = new("flow.test.report.v1", """{"phase":"failed"}""");
        GraphExecutionInput input = Input();

        GraphExecution execution = GraphExecution.Restore(
            Record(input, TestNodeCapabilities.Executor, report),
            input,
            gateway,
            TestNodeCapabilities.Build());

        Assert.Equal(TestNodeCapabilities.Executor, execution.Request.Executor);
        Assert.Equal(report, execution.Unit.Snapshot().Data.Find(report.Format));
        Assert.Equal(report, gateway.Plan?.Data.Find(report.Format));
    }

    [Fact(DisplayName = "恢复拒绝执行器身份与步骤不匹配的记录")]
    public void RestoreRejectsARecordFromAnotherExecutor()
    {
        ExecutorIdentity other = new("其他执行器");
        GraphExecutionInput input = Input();

        Assert.Throws<FormatException>(() => GraphExecution.Restore(
            Record(input, other, new ExecutionPayload("flow.test.report.v1", "{}")),
            input,
            new RecordingGateway(),
            TestNodeCapabilities.Build()));
    }

    /// <summary>按给定执行器与载荷建立一条已收口的执行记录，步骤取请求的步骤。</summary>
    private static ExecutionRecord Record(
        GraphExecutionInput input,
        ExecutorIdentity executor,
        ExecutionPayload report) =>
        new(
            new ExecutionId(1),
            GraphExecution.BuildRequest(input, TestNodeCapabilities.Build()).Step,
            executor,
            ExecutionState.Failed,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [new ExecutionFailure("Test.Failure", "失败。")],
            ExecutionData.Of(report),
            [],
            null,
            null);

    [Fact(DisplayName = "契约与最终产出都取自输出状态派生属性")]
    public async Task ContractAndOutputComeFromTheOutputState()
    {
        PortName conclusion = new("结论");
        GraphExecutionInput input = Input() with
        {
            OutputPorts = [new Port(conclusion, PortTypes.Text)],
        };
        GraphExecution execution = NewExecution(input);

        await SubmitAsync(execution, [new ExecutionOutputValue(new ExecutionPortName(conclusion.Value), "内容")]);

        Assert.Equal(ExecutionState.Succeeded, execution.State);
        IReadOnlyDictionary<PortName, PortValue> ports =
            execution.Contract.Ports ?? throw new InvalidOperationException("契约应给出已交回端口。");
        Assert.Equal("内容", ports[conclusion].Text);
        Assert.Equal(
            [conclusion],
            execution.Output?.Values.Select(value => new PortName(value.Port.Value)) ?? []);
    }

    [Fact(DisplayName = "未收口的执行既没有最终产出也没有契约端口")]
    public void AnUnsettledExecutionHasNoOutputAndNoContractPorts()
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

    private static Task<ErrorOr<Success>> SubmitAsync(
        GraphExecution execution,
        IReadOnlyList<ExecutionOutputValue> values) =>
        Runtime().RunAsync(
            execution.Unit,
            new ExecutionInvocation(
                execution.Request.Step,
                execution.Request.Executor,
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


            public ExecutorIdentity Executor => requests.Request.Executor;

            public ExecutionData Data => ExecutionData.Empty;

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

    private static GraphExecution NewExecution() => NewExecution(Input());

    private static GraphExecution NewExecution(GraphExecutionInput input)
    {
        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());
        IExecution unit = Runtime().Create(
            new ExecutionId(1),
            request);
        ((IProcessRecordAttachable)unit).AttachRecordWriter(new NullRecordWriter());

        return new GraphExecution(input, unit, 0, TestNodeCapabilities.Build());
    }

    private static GraphExecutionInput Input() => new()
    {
        Task = new TaskId(1),
        Node = NodePath.Of("实施"),
        Type = TestNodeTypes.Executable,
    };

    /// <summary>只记录最后一次恢复计划并落到执行核的执行网关，其他调用表示测试越界。</summary>
    private sealed class RecordingGateway : ITaskExecutionGateway
    {
        private readonly Kernel.Execution.ExecutionRuntime _runtime = Runtime();

        /// <summary>最后一次收到的恢复计划，没有恢复时为空。</summary>
        internal ExecutionRestorePlan? Plan { get; private set; }

        public IExecution Open(ITaskFlowContext owner, ExecutionRequest request) =>
            throw new NotSupportedException();

        public ErrorOr<(IExecution Execution, ITaskFlowContext Owner)> FindOwned(ExecutionId id) =>
            throw new NotSupportedException();

        public IExecution Restore(ExecutionRestorePlan plan)
        {
            Plan = plan;

            return _runtime.Restore(plan);
        }

        public ErrorOr<PreparedExecutionRestore> PrepareRestore(ExecutionRestoreContext context) =>
            throw new NotSupportedException();

        public Task<ErrorOr<Success>> RunAsync(
            IExecution execution,
            ExecutionInvocation invocation) => throw new NotSupportedException();

        public Task<ErrorOr<Success>> RunRestoreAsync(
            IExecution execution,
            IExecution source,
            PreparedExecutionRestore prepared) => throw new NotSupportedException();

        public void Interrupt(IExecution execution, string reason) => throw new NotSupportedException();

        public void Reject(IExecution execution, string reason) => throw new NotSupportedException();
    }
}