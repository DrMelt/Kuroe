using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

/// <summary>Llm 节点的输出投影：在模型交回的端口之外补上 Context 输出。</summary>
public sealed class LlmNodeOutputProjection(LlmNodeType type) : INodeOutputProjection
{
    /// <inheritdoc/>
    public Publication Project(
        ExecutionId execution,
        GraphExecutionInput input,
        Publication submitted,
        ExecutionOutput output)
    {
        if (type.Parameters is not { ContextOutput: { } contextOutput, ContextInputs: { Count: > 0 } contextInputs })
        {
            return submitted;
        }

        List<ContextValue> context =
        [
            .. input.Inputs
                .Where(value => contextInputs.Contains(value.Port))
                .Select(value => value.Value),
        ];

        Dictionary<PortName, IReadOnlyList<ContextValue>> content = new(submitted.Content)
        {
            [contextOutput] = context,
        };
        Dictionary<PortName, bool> triggers = new(submitted.Triggers)
        {
            [contextOutput] = true,
        };

        return new Publication(submitted.Revision, triggers, content);
    }
}
