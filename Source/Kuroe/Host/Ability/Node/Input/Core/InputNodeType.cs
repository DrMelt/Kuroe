using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Host.Ability.Node.Input;

/// <summary>输入节点类型：启动执行后等待用户回答，回答即产出放行下游。</summary>
public sealed class InputNodeType(InputParameters? parameters)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public InputParameters? Parameters { get; } = parameters;

    /// <summary>类型名。</summary>
    public NodeKind Kind => InputNodeTypes.Name;

    /// <summary>本类型的执行器身份，与本类型执行器绑定给出的身份一致。</summary>
    public ExecutorIdentity Executor => InputExecutionReports.Executor;

    /// <summary>输入节点类型的静态形状。</summary>
    public NodeTypeShape Shape => InputNodeTypes.Shape;

    /// <summary>输入节点的输出由执行器直接产出。</summary>
    public NodeOutputOrigin OutputOrigin(Port port) => NodeOutputOrigin.Executor;

    /// <summary>输入节点的类型规则：只以用户输入为产出。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        void Reject(bool condition, string message)
        {
            if (condition)
            {
                fail(scope.Node(node.Label.Value, message));
            }
        }

        Reject(node.Outputs.Count > 1, "输入节点最多声明一个输出端口，回答写入该端口。");
        Reject(node.Outputs.Any(port => port.Trigger), "输入节点的输出端口不能使用触发。");
    }
}
