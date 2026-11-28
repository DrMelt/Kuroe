using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Maf.Definition;

namespace Kuroe.Host.FlowIntegration.Maf;

/// <summary>输入节点的输出投影：把用户回答投影为承载文本的输出端口。</summary>
public sealed class MafInputOutputProjection : IMafStepOutputProjection
{
    /// <inheritdoc/>
    public IReadOnlyList<MafStepOutput> Project(
        MafStep step,
        IReadOnlyList<MafStepInput> inputs,
        ExecutionSnapshot snapshot,
        IReadOnlyList<MafStepOutput> outputs)
    {
        if (snapshot.Output is not { Kind: ExecutionOutputKind.Content } output
            || output.Content.Length == 0)
        {
            return outputs;
        }

        List<MafStepOutput> projected = [.. outputs];
        foreach (MafOutputPort port in step.OutputPorts().Where(port => port.Kind == ExecutionPortKind.Text))
        {
            projected.Add(new MafStepOutput(step.Id, port.Name, output.Content));
        }

        return projected;
    }
}