using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Host.Ability.Node.Command;

/// <summary>命令节点类型：按命令变量展开执行目录与参数并执行一次命令，把合并输出作为执行器文本端口产出。</summary>
public sealed class CommandNodeType(CommandExecutionParameters? parameters)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public CommandExecutionParameters? Parameters { get; } = parameters;

    /// <summary>类型名。</summary>
    public NodeKind Kind => CommandNodeTypes.Name;

    /// <summary>本类型的执行器身份，与本类型执行器绑定给出的身份一致。</summary>
    public ExecutorIdentity Executor => CommandExecutionReports.Executor;

    /// <summary>命令节点类型的静态形状。</summary>
    public NodeTypeShape Shape => CommandNodeTypes.Shape;

    /// <summary>命令输出由执行器直接产出。</summary>
    public NodeOutputOrigin OutputOrigin(Port port) => NodeOutputOrigin.Executor;

    /// <summary>命令节点的类型规则：Directory 的变量映射给出执行目录，其余输入只作触发。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        void Reject(bool condition, string message)
        {
            if (condition)
            {
                fail(scope.Node(node.Label.Value, message));
            }
        }

        Reject(!node.Inputs.Any(port => port.Type.Semantics == PortSemantics.Signal),
            "命令执行节点必须声明至少一个 Signal 输入端口作为触发。");

        IReadOnlySet<string> variablePorts = CommandVariables.Validate(node, Parameters, message =>
            fail(scope.Node(node.Label.Value, message)));
        Reject(node.Inputs.Any(port => PortRules.CarriesText(port.Type) && !variablePorts.Contains(port.Name.Value)),
            "命令执行节点的 Text 输入必须是命令变量端口。");

        Reject(node.Spec?.MaxExecutions is { } limit && limit < 1, "MaxExecutions 必须是正整数。");
    }
}
