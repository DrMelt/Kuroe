using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>一次图执行的本轮契约状态：已交回的图端口值与已上报的无法完成上报。</summary>
public sealed record GraphExecutionContract(
    IReadOnlyDictionary<PortName, PortValue>? Ports = null,
    CannotCompleteReport? CannotComplete = null)
{
    /// <summary>没有交回端口、没有上报无法完成的契约。</summary>
    public static GraphExecutionContract Empty { get; } = new();
}