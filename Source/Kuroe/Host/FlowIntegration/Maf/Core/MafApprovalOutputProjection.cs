using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Maf.Definition;

namespace Kuroe.Host.FlowIntegration.Maf;

/// <summary>审批节点的输出投影：把停驻输入按同名输出端口投影为步骤产出。</summary>
public sealed class MafApprovalOutputProjection : IMafStepOutputProjection
{
    /// <inheritdoc/>
    public IReadOnlyList<MafStepOutput> Project(
        MafStep step,
        IReadOnlyList<MafStepInput> inputs,
        ExecutionSnapshot snapshot,
        IReadOnlyList<MafStepOutput> outputs)
    {
        List<MafStepOutput> projected = [.. outputs];
        projected.AddRange(step.OutputPorts()
            .Select(port => Forward(step, inputs, port))
            .OfType<MafStepOutput>());

        return projected;
    }

    private static MafStepOutput? Forward(
        MafStep step,
        IReadOnlyList<MafStepInput> inputs,
        MafOutputPort port)
    {
        MafStepInput? input = inputs.FirstOrDefault(candidate => candidate.Port == port.Name);

        return input is null
            ? null
            : new MafStepOutput(step.Id, port.Name, input.Text)
            {
                Context = input.Context,
            };
    }
}