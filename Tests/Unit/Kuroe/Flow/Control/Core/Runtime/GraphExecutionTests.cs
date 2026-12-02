using Kuroe.Flow.Control.Runtime;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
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
                    Kuroe.FlowDescription.Definition.Shared.Ports.PortTypes.Text,
                    description: "结论文本"),
            ],
        };

        Kernel.Execution.Shared.Request.ExecutionRequest request = GraphExecution.BuildRequest(input);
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

        Kernel.Execution.Shared.Request.ExecutionRequest request = GraphExecution.BuildRequest(input);
        Kernel.Execution.Shared.Ports.ExecutionInputPort port = Assert.Single(request.InputPorts);

        Assert.Equal("目标", port.Name.Value);
        Assert.Equal("本次目标", port.Description);
    }

    private static GraphExecution Create()
    {
        GraphExecutionInput input = Input();
        Kernel.Execution.Shared.Request.ExecutionRequest request = GraphExecution.BuildRequest(input);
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