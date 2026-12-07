using ErrorOr;
using Kuroe.Flow.Control.Runtime;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Records.Shared;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Restore;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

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
        GraphExecution execution = Create();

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
                new FlowDescription.Definition.Shared.Ports.Port(
                    new PortName("结论"),
                    FlowDescription.Definition.Shared.Ports.PortTypes.Text,
                    description: "结论文本"),
            ],
        };

        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());
        Kernel.Execution.Shared.Ports.ExecutionOutputPort port = Assert.Single(request.OutputPorts);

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
                new FlowDescription.Definition.Shared.Ports.InputPort(
                    new PortName("目标"),
                    description: "本次目标"),
            ],
        };

        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());
        Kernel.Execution.Shared.Ports.ExecutionInputPort port = Assert.Single(request.InputPorts);

        Assert.Equal("目标", port.Name.Value);
        Assert.Equal("本次目标", port.Description);
    }

    [Fact(DisplayName = "恢复的执行器身份与报告取自执行记录")]
    public void Restore_takes_the_executor_and_the_report_from_the_record()
    {
        RecordingGateway gateway = new();
        ExecutionReport report = new(TestNodeCapabilities.Executor, "flow.test.report.v1", """{"phase":"failed"}""");
        GraphExecutionInput input = Input();

        GraphExecution execution = GraphExecution.Restore(
            Record(input, TestNodeCapabilities.Executor, report),
            input,
            gateway,
            TestNodeCapabilities.Build());

        Assert.Equal(TestNodeCapabilities.Executor, execution.Request.Executor);
        Assert.Equal(report, execution.Unit.Snapshot().Report);
        Assert.True(execution.Unit.Snapshot().Report.IsRecorded);
        Assert.Equal(report, gateway.Plan?.Report);
    }

    [Fact(DisplayName = "恢复拒绝执行器身份与步骤不匹配的记录")]
    public void Restore_rejects_a_record_from_another_executor()
    {
        ExecutorIdentity other = new("其他执行器");
        GraphExecutionInput input = Input();

        Assert.Throws<FormatException>(() => GraphExecution.Restore(
            Record(input, other, new ExecutionReport(other, "flow.test.report.v1", "{}")),
            input,
            new RecordingGateway(),
            TestNodeCapabilities.Build()));
    }

    /// <summary>按给定执行器与报告建立一条已收口的执行记录，步骤取请求的步骤。</summary>
    private static ExecutionRecord Record(
        GraphExecutionInput input,
        ExecutorIdentity executor,
        ExecutionReport report) =>
        new(
            new ExecutionId(1),
            GraphExecution.BuildRequest(input, TestNodeCapabilities.Build()).Step,
            executor,
            ExecutionState.Failed,
            "失败",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            ["失败。"],
            new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
            [],
            null,
            null,
            null,
            report,
            null);

    private static GraphExecution Create()
    {
        GraphExecutionInput input = Input();
        ExecutionRequest request = GraphExecution.BuildRequest(input, TestNodeCapabilities.Build());
        IExecution unit = Runtime().Create(
            new ExecutionId(1),
            request);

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