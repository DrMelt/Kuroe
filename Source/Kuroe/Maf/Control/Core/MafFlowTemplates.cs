using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Maf.Control;

/// <summary>MAF 流程的模板来源：宿主定义的流程进入流程目录，承载内容的开始端口按内容输入提交。
/// 宿主给出当前模型来源时模型端口按宿主给值呈现，否则按内容输入呈现。</summary>
public sealed class MafFlowTemplates(IMafFlowSource flows, bool hostModel = false) : IFlowTemplateSource
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() => [.. flows.All().Select(Template)];

    /// <inheritdoc/>
    public ErrorOr<FlowTemplateView> Find(FlowName name)
    {
        ErrorOr<MafFlowDefinition> found = flows.Find(name);

        return found.IsError ? found.ErrorsOrEmptyList : Template(found.Value);
    }

    private static string? ModelOf(MafStep step)
    {
        if (step.ModelPort is null)
        {
            return null;
        }

        return step.NeedsFlowModel ? "流程级模型" : step.ModelSource;
    }

    private FlowTemplateView Template(MafFlowDefinition definition)
    {
        List<FlowStepView> steps =
        [
            .. definition.Steps.Select(step => new FlowStepView(
                step.Path.Value,
                step.Label,
                step.Kind ?? "Maf",
                FlowItemState.Pending,
                [.. step.InputPorts.Select(MafPortView.Input)],
                [.. step.OutputPorts().Select(MafPortView.Output)],
                [],
                step.MaxExecutions,
                step.InvocationFactory.Executor)
            {
                GroupPath = step.GroupPath,
                Model = ModelOf(step),
                Attributes =
                [
                    .. step.Attributes.Select(attribute => new FlowAttributeView(attribute.Name, attribute.Value)),
                ],
                SourceBindings =
                [
                    .. step.InputPorts
                        .Where(input => input.Source is { Length: > 0 })
                        .Select(input => FlowSourceBinding.From(input.Name.Value, input.Source!)),
                ],
            }),
        ];
        Dictionary<string, FlowItemState> states = steps.ToDictionary(
            step => step.Path,
            _ => FlowItemState.Pending);
        IReadOnlyList<MafGrouping.Group> groups = MafGrouping.Build(definition);
        IReadOnlyList<FlowGroupView> views = MafGrouping.Views(groups, states);

        return new FlowTemplateView(
            definition.Name.Value,
            definition.Description,
            [.. definition.StartPorts.Select(port => MafPortView.Template(
                port,
                hostModel && definition.RequiresModel && port.Name == MafFlowDefinition.ModelPort))],
            steps,
            views,
            new FlowImplementation(MafFlowIdentity.Implementation),
            FlowPageShapes.Block,
            MafSections.Of(steps, views, checkpoint: null))
        {
            Engine = "MAF 流程",
        };
    }
}