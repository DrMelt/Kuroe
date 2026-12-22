using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.FlowDescription.Semantics.Contract;

namespace Kuroe.FlowDescription.Semantics;

/// <summary>启动计划构造：把解析完成的节点来源记录整理为启动方式、输入顺序、启动组、静态门限与容器发布计划。</summary>
internal static class FlowActivationPlanner
{
    /// <summary>按节点表构造启动计划与容器计划。</summary>
    internal static FlowPlans Build(IReadOnlyList<FlowSemanticNode> nodes)
    {
        Dictionary<NodePath, FlowActivationPlan> activations = [];
        Dictionary<NodePath, FlowContainerPlan> containers = [];
        foreach (FlowSemanticNode node in nodes)
        {
            if (node.IsExecutable)
            {
                activations[node.Path] = Activation(node);
                continue;
            }

            if (node.Spec.IsContainer)
            {
                containers[node.Path] = Container(node);
            }
        }

        return new FlowPlans(activations, containers);
    }

    /// <summary>执行节点的启动计划。输入顺序把 Context 端口放在最前，其余保持声明与连接顺序。</summary>
    private static FlowActivationPlan Activation(FlowSemanticNode node)
    {
        IReadOnlyList<FlowSemanticInput> ordered =
        [
            .. node.Inputs
                .OrderBy(input => input.Port.Type.Semantics == PortSemantics.Context ? 0 : 1),
        ];
        List<FlowInputGroup> groups = [];
        foreach (int index in ordered.Where(input => input.IsLinked).Select(input => input.Group).Distinct().Order())
        {
            groups.Add(new FlowInputGroup(
                index,
                [.. ordered.Where(input => input.IsLinked && input.Group == index)]));
        }

        FlowStartMode startMode = StartMode(node, ordered);
        bool startsOnStart = startMode is FlowStartMode.External or FlowStartMode.StaticOnly
            || groups.Any(group => group.Inputs.All(input => input.Binding is { IsStart: true }));

        return new FlowActivationPlan(
            node.Path,
            startMode,
            startsOnStart,
            ordered,
            groups,
            [.. ordered.Where(input => input.IsBound)],
            node.Spec.Spec?.MaxExecutions ?? ExecutableSpec.DefaultMaxExecutions,
            node.Spec.Spec?.Emission ?? NodeEmission.Repeated);
    }

    /// <summary>容器计划：发布来源、触发门控输入、发布触发与发布上限。</summary>
    private static FlowContainerPlan Container(FlowSemanticNode node) =>
        new(
            node.Path,
            [.. (node.Spec.Nodes ?? []).Select(child => node.Path.Append(child.Label))],
            [.. node.Inputs.Where(input => input.IsLinked
            && (input.Port.Optional || input.Condition != TriggerCondition.Positive)
            && ForwardingOf(node, input.Port.Name) == ForwardMode.Signal)],
            node.PublishTrigger,
            node.Spec.MaxExecutions ?? int.MaxValue);

    /// <summary>启动方式：外部激活优先，其次无动态连接且输入可静态确定，其余由来源驱动。</summary>
    private static FlowStartMode StartMode(
        FlowSemanticNode node,
        IReadOnlyList<FlowSemanticInput> inputs)
    {
        if (node.Spec.Type?.Shape.StartsUnaided == true)
        {
            return FlowStartMode.External;
        }

        if (!inputs.Any(input => input.IsLinked) && inputs.All(StaticSatisfied))
        {
            return FlowStartMode.StaticOnly;
        }

        return FlowStartMode.Driven;
    }

    /// <summary>输入是否不需要动态来源即可确定：静态输入、默认值、装配期常量、运行期常量或未接线的可选输入。</summary>
    /// <summary>容器输入的转发方式：显式优先，未写按绑定提供值推断 Constant，其余按 Signal。</summary>
    private static ForwardMode ForwardingOf(FlowSemanticNode node, PortName port)
    {
        if (node.Spec.Forwarding is { } forwarding && forwarding.TryGetValue(port, out ForwardMode mode))
        {
            return mode;
        }

        return node.Inputs.Any(input => input.Port.Name == port && input.IsBound)
            ? ForwardMode.Constant
            : ForwardMode.Signal;
    }

    private static bool StaticSatisfied(FlowSemanticInput input)
    {
        if (input.IsBound)
        {
            return true;
        }

        if (input.IsLinked)
        {
            return false;
        }

        if (input.Port.Optional && input.Source.Kind == FlowSourceKind.Missing)
        {
            return true;
        }

        return input.Source.Kind is FlowSourceKind.Default
            or FlowSourceKind.StartFixed
            or FlowSourceKind.NodeConstant
            or FlowSourceKind.RuntimeConstant;
    }
}

/// <summary>一条流程的启动计划集合。</summary>
internal sealed record FlowPlans(
    IReadOnlyDictionary<NodePath, FlowActivationPlan> Activations,
    IReadOnlyDictionary<NodePath, FlowContainerPlan> Containers);