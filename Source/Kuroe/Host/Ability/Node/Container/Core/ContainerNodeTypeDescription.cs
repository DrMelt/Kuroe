using Kuroe.FlowDescription.Compilation.Contract.NodeTypes;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Nodes;

namespace Kuroe.Host.Ability.Node.Container;

/// <summary>容器的描述契约：类型实例由容器类型提供，不接受任何类型参数。</summary>
internal sealed class ContainerNodeTypeDescription : INodeTypeDescription
{
    /// <summary>形状所属的节点类型名。</summary>
    public NodeKind Kind => ContainerNodeTypes.Name;

    /// <summary>容器的静态形状。</summary>
    public NodeTypeShape Shape => ContainerNodeTypes.Shape;

    /// <summary>容器不声明类型参数。</summary>
    public IReadOnlyList<ParameterField> Fields { get; } = [];

    /// <summary>容器的类型实例，参数段没有内容。</summary>
    public INodeType Read(IParameterReader values, ValidationMessageHandler fail) => ContainerNodeTypes.Type;
}