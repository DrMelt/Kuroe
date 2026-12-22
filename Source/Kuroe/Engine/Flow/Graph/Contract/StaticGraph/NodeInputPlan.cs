
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.StaticGraph;

/// <summary>节点输入侧的编译期方案：产出模式、启动组、静态启动条件与执行次数上限。
/// 方案在编译期一次算出，就绪判定由运行期读取它，不再反复扫图。</summary>
public sealed record NodeInputPlan
{
    /// <summary>启动组，按组号排序；容器为发布来源、发布触发与门控输入的单一组。</summary>
    public IReadOnlyList<InputGroup> Groups { get; init; } = [];

    /// <summary>容器发布内容的来源绑定，即发布来源；执行节点为空。</summary>
    public IReadOnlyList<InputBinding> ContentBindings { get; init; } = [];

    /// <summary>执行或发布次数上限。</summary>
    public int MaxExecutions { get; init; } = ExecutableSpec.DefaultMaxExecutions;

    /// <summary>产出模式：逐次发布或首次发布后冻结。</summary>
    public NodeEmission Emission { get; init; } = NodeEmission.Repeated;

    /// <summary>静态启动条件：绑定的运行期常量产出未发布时节点不启动。</summary>
    public IReadOnlyList<InputBinding> StaticBindings { get; init; } = [];

    /// <summary>启动方式：动态来源驱动、静态输入就绪后执行一次，或由外部输入启动。</summary>
    public NodeStartMode StartMode { get; init; } = NodeStartMode.Driven;

    /// <summary>是否全部输入静态且没有动态启动组，静态输入就绪后执行一次。</summary>
    public bool StaticOnly => StartMode == NodeStartMode.StaticOnly;

    /// <summary>执行节点的方案：驱动绑定按组聚合，全部输入静态且没有入边时静态输入就绪后执行一次。</summary>
    public static NodeInputPlan Of(
        ExecutableSpec spec,
        IReadOnlyList<InputBinding> incoming,
        IReadOnlyList<InputPort> inputs,
        IReadOnlyList<InputBinding> staticBindings,
        IReadOnlyList<PortName> boundInputs) => new()
        {
            Groups =
        [
            .. incoming
                .Where(binding => binding.Drives)
                .GroupBy(binding => binding.Group)
                .OrderBy(group => group.Key)
                .Select(group => new InputGroup([.. group])),
        ],
            MaxExecutions = spec.MaxExecutions ?? ExecutableSpec.DefaultMaxExecutions,
            Emission = spec.Emission,
            StaticBindings = staticBindings,
            StartMode = incoming.Count == 0
            && inputs.Where(port => !port.Optional).All(port =>
                boundInputs.Contains(port.Name)
                || staticBindings.Any(binding => binding.TargetInput == port.Name)
                || port.Default is not null)
                ? NodeStartMode.StaticOnly
                : NodeStartMode.Driven,
        };

    /// <summary>容器的方案：一个启动组包含发布来源、发布触发与门控输入。发布来源的取法由容器的输出绑定与触发决定。
    /// 没有输出绑定且没有触发时按全部直接成员；有触发时内容来源只参与齐备，触发来源驱动发布。</summary>
    public static NodeInputPlan Of(ContainerNode container)
    {
        IReadOnlyList<InputBinding> content = Content(container);
        IReadOnlyList<InputBinding> gates =
            [.. container.InputBindings?.Values.Where(binding => binding.Role == BindingRole.Gate) ?? []];

        List<InputBinding> group = [];
        if (container.PublishTrigger is { } trigger)
        {
            group.AddRange(content.Select(binding => binding with { Role = BindingRole.Gate }));
            group.Add(trigger);
        }
        else
        {
            group.AddRange(content);
        }

        group.AddRange(gates);

        return new()
        {
            Groups = group.Count > 0 ? [new InputGroup(group)] : [],
            ContentBindings = content,
            MaxExecutions = container.MaxExecutions,
        };
    }

    /// <summary>容器发布内容的来源：有输出绑定时取输出来源，有触发时内容可以为空，其余按全部直接成员。</summary>
    private static IReadOnlyList<InputBinding> Content(ContainerNode container)
    {
        if (container.OutputBindings is { Count: > 0 } bindings)
        {
            return
            [
                .. bindings.Values
                    .Select(binding => binding.Source)
                    .Distinct()
                    .Select(source => InputBinding.Member(container.Path, source)),
            ];
        }

        if (container.PublishTrigger is not null)
        {
            return [];
        }

        return [.. container.Children.Select(child => InputBinding.Member(container.Path, child.Path))];
    }

    /// <summary>由外部输入启动的节点方案：没有来源组与静态条件，等待型节点由外部交付激活。</summary>
    public static NodeInputPlan External() => new()
    {
        MaxExecutions = int.MaxValue,
        StartMode = NodeStartMode.External,
    };
}