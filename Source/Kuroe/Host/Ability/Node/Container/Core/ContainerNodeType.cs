using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Nodes;

namespace Kuroe.Host.Ability.Node.Container;

/// <summary>容器类型：组织成员并限定作用域，自身不执行，发布来源齐备且启动组未抑制时发布。图流程内置，运行期对象由图流程控制建立。</summary>
internal sealed class ContainerNodeType : INodeType, INodeTypeValidation
{
    /// <summary>类型名。</summary>
    public NodeKind Kind => ContainerNodeTypes.Name;

    /// <summary>容器类型的静态形状。</summary>
    public NodeTypeShape Shape => ContainerNodeTypes.Shape;

    /// <summary>容器的类型规则：发布次数上限。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        if (node.MaxExecutions is { } limit && limit < 1)
        {
            fail(scope.Node(node.Label.Value, "MaxExecutions 必须是正整数。"));
        }
    }
}
