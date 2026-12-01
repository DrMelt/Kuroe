using Kuroe.FlowDescription.Description.Shared.Reporting;
using Kuroe.FlowDescription.Definition.Shared.Validation;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Host.Ability.Node.Command;

/// <summary>命令节点类型：按命令变量展开执行目录与参数并执行一次命令，把合并输出按内容产出发布到文本端口。</summary>
public sealed class CommandNodeType(CommandExecutionParameters? parameters)
    : INodeType, INodeTypeValidation
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public CommandExecutionParameters? Parameters { get; } = parameters;

    /// <summary>类型名。</summary>
    public NodeKind Kind => CommandNodeTypes.Name;

    /// <summary>命令节点类型的静态形状。</summary>
    public NodeTypeShape Shape => CommandNodeTypes.Shape;

    /// <summary>命令变量映射到的输入端口，按名读取，不进入执行内容。</summary>
    public IReadOnlyCollection<PortName> ParameterPorts =>
        [.. (Parameters?.Variables.Values ?? []).Select(name => new PortName(name))];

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
