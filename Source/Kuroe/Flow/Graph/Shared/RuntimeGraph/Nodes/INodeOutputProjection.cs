using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;

namespace Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;

/// <summary>节点把一次执行的产出投影为节点发布。投影可以补上实现产出的端口，也可以完全接管发布。</summary>
public interface INodeOutputProjection
{
    /// <summary>按一次执行、已交回端口的发布与执行产出构造节点发布。</summary>
    Publication Project(
        ExecutionId execution,
        GraphExecutionInput input,
        Publication submitted,
        ExecutionOutput output);
}