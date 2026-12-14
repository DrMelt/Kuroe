using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Nodes;

namespace Kuroe.FlowDescription.Definition.Contract.Validation;

/// <summary>节点类型校验的分派：类型实现校验契约时调用，否则给出配置错误。</summary>
public static class NodeTypeValidation
{
    /// <summary>校验一个节点，类型未实现校验契约时经 <paramref name="fail"/> 报出。</summary>
    public static void Validate(this INodeType type, NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        if (type is INodeTypeValidation validation)
        {
            validation.Validate(node, scope, fail);
            return;
        }

        fail(scope.Node(node.Label.Value, $"节点类型 {type.Kind.Value} 没有实现校验契约。"));
    }
}