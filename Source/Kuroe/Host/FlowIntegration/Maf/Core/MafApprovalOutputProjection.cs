using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Maf.Definition;

namespace Kuroe.Host.FlowIntegration.Maf;

/// <summary>审批节点的输出投影：把停驻输入按同名输出端口聚合为步骤产出。</summary>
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
        foreach (MafOutputPort port in step.OutputPorts())
        {
            MafStepInput[] content = [.. inputs
                .Where(input => input.Port == port.Name && input.Role == ExecutionPortRole.Content)
                .OrderBy(input => input.Order)];
            projected.Add(Forward(step, port, content));
        }

        return projected;
    }

    private static MafStepOutput Forward(
        MafStep step,
        MafOutputPort port,
        IReadOnlyList<MafStepInput> inputs)
    {
        if (port.Kind == ExecutionPortKind.Context)
        {
            List<MafContextValue> context = [.. inputs.SelectMany(Context)];
            return new MafStepOutput(step.Id, port.Name, ContextText(context))
            {
                Context = context,
            };
        }

        string text = port.Kind == ExecutionPortKind.Text
            ? string.Join("\n\n", inputs.Select(input => input.Text).Where(text => text.Length > 0))
            : string.Empty;

        return new MafStepOutput(step.Id, port.Name, text);
    }

    private static IReadOnlyList<MafContextValue> Context(MafStepInput input)
    {
        if (input.Context.Count > 0)
        {
            return input.Context;
        }

        return input.Text.Length > 0
            ? [new MafContextValue(input.Port, input.Text, input.Source)]
            : [];
    }

    private static string ContextText(IReadOnlyList<MafContextValue> context) =>
        string.Join("\n\n", context.Select(value => value.Text).Where(text => text.Length > 0));
}