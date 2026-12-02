using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Maf.Definition;

namespace Kuroe.Host.FlowIntegration.Flows;

/// <summary>Llm 步骤的输出投影：在模型交回的端口之外补上 Context 输出。</summary>
public sealed class MafLlmOutputProjection(LlmNodeType type) : IMafStepOutputProjection
{
    /// <inheritdoc/>
    public IReadOnlyList<MafStepOutput> Project(
        MafStep step,
        IReadOnlyList<MafStepInput> inputs,
        ExecutionSnapshot snapshot,
        IReadOnlyList<MafStepOutput> outputs)
    {
        if (type.Parameters is not { ContextOutput: { } contextOutput, ContextInputs: { Count: > 0 } contextInputs })
        {
            return outputs;
        }

        List<MafContextValue> context = [];
        foreach (MafStepInput input in inputs
            .Where(input => contextInputs.Contains(input.Port))
            .OrderBy(input => input.Order))
        {
            if (input.Context.Count > 0)
            {
                context.AddRange(input.Context);
            }
            else if (input.Text.Length > 0)
            {
                context.Add(new MafContextValue(input.Port, input.Text, input.Source));
            }
        }

        string text = string.Join("\n\n", context.Select(value => value.Text).Where(text => text.Length > 0));

        return
        [
            .. outputs.Where(output => output.Port != contextOutput),
            new MafStepOutput(step.Id, contextOutput, text)
            {
                Context = context,
            },
        ];
    }
}
