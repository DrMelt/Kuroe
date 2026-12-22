using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 运行期状态键：作用域与名称由类型对象给出，编码集中在这里。</summary>
internal readonly record struct MafStateKey(MafStateScope Scope, MafStateName Name)
{
    internal string ScopeText => Scope.Encode();

    internal string NameText => Name.Encode();

    /// <summary>节点元状态键。</summary>
    internal static MafStateKey Meta(MafNodeId node, MafStateName name) =>
        new(MafStateScope.Meta(node), name);

    /// <summary>节点实例状态键。</summary>
    internal static MafStateKey Instance(MafNodeId node, MafInstanceId instance, MafStateName name) =>
        new(MafStateScope.Instance(node, instance), name);

    /// <summary>拼接绑定各段并转义，分隔字符不会产生碰撞。</summary>
    internal static string Binding(params string[] parts) =>
        string.Join('|', parts.Select(Uri.EscapeDataString));
}

/// <summary>状态作用域的种类。</summary>
internal enum MafStateScopeKind
{
    /// <summary>节点元状态。</summary>
    Meta,

    /// <summary>节点实例状态。</summary>
    Instance,
}

/// <summary>状态作用域：节点元状态或节点实例状态。</summary>
internal readonly record struct MafStateScope(
    MafStateScopeKind Kind,
    MafNodeId Node,
    MafInstanceId InstanceId)
{
    /// <summary>节点元状态作用域。</summary>
    internal static MafStateScope Meta(MafNodeId node) =>
        new(MafStateScopeKind.Meta, node, MafInstanceId.Root);

    /// <summary>节点实例状态作用域。</summary>
    internal static MafStateScope Instance(MafNodeId node, MafInstanceId instance) =>
        new(MafStateScopeKind.Instance, node, instance);

    /// <summary>编码为 MAF 状态作用域文本。</summary>
    internal string Encode() => Kind switch
    {
        MafStateScopeKind.Meta => $"maf:{Node.Value}:meta",
        MafStateScopeKind.Instance => $"maf:{Node.Value}:instance:{InstanceId.Key}",
        _ => throw new InvalidOperationException($"未知状态作用域 {Kind}。"),
    };
}
/// <summary>状态名称的种类。</summary>
internal enum MafStateNameKind
{
    /// <summary>当前实例内的执行次数。</summary>
    Count,

    /// <summary>当前实例内的发布标记。</summary>
    Published,

    /// <summary>外部激活标记。</summary>
    Activated,

    /// <summary>容器实例表。</summary>
    Instances,

    /// <summary>容器当前实例。</summary>
    CurrentInstance,

    /// <summary>容器实例发布次数。</summary>
    Publications,

    /// <summary>步骤产出的发布版本。</summary>
    OutputRevision,

    /// <summary>步骤输入绑定的文本。</summary>
    Text,

    /// <summary>步骤输入绑定的触发位。</summary>
    Fires,

    /// <summary>步骤输入绑定的 Context。</summary>
    Context,

    /// <summary>步骤输入绑定的来源版本。</summary>
    Revision,

    /// <summary>步骤输入绑定的已见标记。</summary>
    Seen,

    /// <summary>步骤输入绑定的已消费版本。</summary>
    Consumed,

    /// <summary>容器来源的已见标记。</summary>
    SourceSeen,

    /// <summary>容器来源的发布版本。</summary>
    SourceRevision,

    /// <summary>容器来源的已消费版本。</summary>
    SourceConsumed,

    /// <summary>容器成员输出的文本。</summary>
    ContainerText,

    /// <summary>容器成员输出的触发位。</summary>
    ContainerFires,

    /// <summary>容器成员输出的 Context。</summary>
    ContainerContext,

    /// <summary>容器在父实例中的发布版本。</summary>
    ContainerOutputRevision,
}

/// <summary>状态名称：种类与可选的绑定、来源或容器标识。</summary>
internal readonly record struct MafStateName(
    MafStateNameKind Kind,
    MafBindingKey? Binding = null,
    MafContainerPortKey? Port = null,
    MafNodeId? Source = null,
    MafNodeId? Container = null)
{
    /// <summary>当前实例内的执行次数。</summary>
    internal static MafStateName Count => new(MafStateNameKind.Count);

    /// <summary>当前实例内的发布标记。</summary>
    internal static MafStateName Published => new(MafStateNameKind.Published);

    /// <summary>外部激活标记。</summary>
    internal static MafStateName Activated => new(MafStateNameKind.Activated);

    /// <summary>容器实例表。</summary>
    internal static MafStateName Instances => new(MafStateNameKind.Instances);

    /// <summary>容器当前实例。</summary>
    internal static MafStateName CurrentInstance => new(MafStateNameKind.CurrentInstance);

    /// <summary>容器实例发布次数。</summary>
    internal static MafStateName Publications => new(MafStateNameKind.Publications);

    /// <summary>步骤产出的发布版本。</summary>
    internal static MafStateName OutputRevision => new(MafStateNameKind.OutputRevision);

    /// <summary>步骤输入绑定的文本。</summary>
    internal static MafStateName Text(MafBindingKey binding) =>
        new(MafStateNameKind.Text, Binding: binding);

    /// <summary>步骤输入绑定的触发位。</summary>
    internal static MafStateName Fires(MafBindingKey binding) =>
        new(MafStateNameKind.Fires, Binding: binding);

    /// <summary>步骤输入绑定的 Context。</summary>
    internal static MafStateName Context(MafBindingKey binding) =>
        new(MafStateNameKind.Context, Binding: binding);

    /// <summary>步骤输入绑定的来源版本。</summary>
    internal static MafStateName Revision(MafBindingKey binding) =>
        new(MafStateNameKind.Revision, Binding: binding);

    /// <summary>步骤输入绑定的已见标记。</summary>
    internal static MafStateName Seen(MafBindingKey binding) =>
        new(MafStateNameKind.Seen, Binding: binding);

    /// <summary>步骤输入绑定的已消费版本。</summary>
    internal static MafStateName Consumed(MafBindingKey binding) =>
        new(MafStateNameKind.Consumed, Binding: binding);

    /// <summary>容器来源的已见标记。</summary>
    internal static MafStateName SourceSeen(MafNodeId source) =>
        new(MafStateNameKind.SourceSeen, Source: source);

    /// <summary>容器来源的发布版本。</summary>
    internal static MafStateName SourceRevision(MafNodeId source) =>
        new(MafStateNameKind.SourceRevision, Source: source);

    /// <summary>容器来源的已消费版本。</summary>
    internal static MafStateName SourceConsumed(MafNodeId source) =>
        new(MafStateNameKind.SourceConsumed, Source: source);

    /// <summary>容器成员输出的文本。</summary>
    internal static MafStateName ContainerText(MafContainerPortKey port) =>
        new(MafStateNameKind.ContainerText, Port: port);

    /// <summary>容器成员输出的触发位。</summary>
    internal static MafStateName ContainerFires(MafContainerPortKey port) =>
        new(MafStateNameKind.ContainerFires, Port: port);

    /// <summary>容器成员输出的 Context。</summary>
    internal static MafStateName ContainerContext(MafContainerPortKey port) =>
        new(MafStateNameKind.ContainerContext, Port: port);

    /// <summary>容器在父实例中的发布版本。</summary>
    internal static MafStateName ContainerOutputRevision(MafNodeId container) =>
        new(MafStateNameKind.ContainerOutputRevision, Container: container);

    /// <summary>编码为 MAF 状态名称文本。</summary>
    internal string Encode() => Kind switch
    {
        MafStateNameKind.Count => "count",
        MafStateNameKind.Published => "published",
        MafStateNameKind.Activated => "activated",
        MafStateNameKind.Instances => "instances",
        MafStateNameKind.CurrentInstance => "current-instance",
        MafStateNameKind.Publications => "publications",
        MafStateNameKind.OutputRevision => "output-revision",
        MafStateNameKind.Text => $"text:{Binding!.Value.Encode()}",
        MafStateNameKind.Fires => $"fires:{Binding!.Value.Encode()}",
        MafStateNameKind.Context => $"context:{Binding!.Value.Encode()}",
        MafStateNameKind.Revision => $"rev:{Binding!.Value.Encode()}",
        MafStateNameKind.Seen => $"seen:{Binding!.Value.Encode()}",
        MafStateNameKind.Consumed => $"use:{Binding!.Value.Encode()}",
        MafStateNameKind.SourceSeen => $"seen:{Source!.Value.Value}",
        MafStateNameKind.SourceRevision => $"rev:{Source!.Value.Value}",
        MafStateNameKind.SourceConsumed => $"use:{Source!.Value.Value}",
        MafStateNameKind.ContainerText => $"text:{Port!.Value.Encode()}",
        MafStateNameKind.ContainerFires => $"fires:{Port!.Value.Encode()}",
        MafStateNameKind.ContainerContext => $"context:{Port!.Value.Encode()}",
        MafStateNameKind.ContainerOutputRevision =>
            $"container-output-revision:{Uri.EscapeDataString(Container!.Value.Value)}",
        _ => throw new InvalidOperationException($"未知状态名称 {Kind}。"),
    };
}

/// <summary>步骤输入绑定的状态标识：目标端口、来源节点与来源端口。</summary>
internal readonly record struct MafBindingKey(PortName Port, MafNodeId? Source, PortName? SourcePort)
{
    /// <summary>编码为绑定文本。</summary>
    internal string Encode() =>
        MafStateKey.Binding(Port.Value, Source?.Value ?? string.Empty, SourcePort?.Value ?? string.Empty);
}

/// <summary>容器成员的输出标识：来源节点与端口。</summary>
internal readonly record struct MafContainerPortKey(MafNodeId Source, PortName Port)
{
    /// <summary>编码为绑定文本。</summary>
    internal string Encode() => MafStateKey.Binding(Source.Value, Port.Value);
}