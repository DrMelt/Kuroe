using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.Runner.Forgejo;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点类型：展开字段占位符并按访问令牌调用 Forgejo API，把返回内容作为执行器文本产出。</summary>
public sealed class ForgejoNodeType(ForgejoNodeParameters? parameters)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public ForgejoNodeParameters? Parameters { get; } = parameters;

    /// <summary>类型名。</summary>
    public NodeKind Kind => ForgejoNodeTypes.Name;

    /// <summary>本类型的执行器身份。</summary>
    public ExecutorIdentity Executor => ForgejoExecutionReports.Executor;

    /// <summary>Forgejo 节点类型的静态形状。</summary>
    public NodeTypeShape Shape => ForgejoNodeTypes.Shape;

    /// <summary>Forgejo 输出由执行器直接产出。</summary>
    public NodeOutputOrigin OutputOrigin(Port port) => NodeOutputOrigin.Executor;

    /// <summary>Forgejo 节点的类型规则：必须声明触发输入，文本输入为字段变量端口，只声明一个输出。</summary>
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
            "Forgejo 节点必须声明至少一个 Signal 输入端口作为触发。");

        IReadOnlyDictionary<string, string> variables =
            Parameters?.Variables ?? new Dictionary<string, string>();
        IReadOnlyList<string> placeholders = Parameters is null
            ? []
            : [.. Parameters.Fields.Values.SelectMany(PathTemplate.Placeholders).Distinct()];
        foreach (string error in VariableMappings.Validate(variables, placeholders, portName =>
            {
                InputPort? port = node.Inputs.Find(new PortName(portName));

                return port is null ? null : PortRules.CarriesText(port.Value.Type);
            }, "Forgejo", "Fields"))
        {
            Reject(true, error);
        }

        HashSet<string> variablePorts = new(variables.Values, StringComparer.Ordinal);
        Reject(node.Inputs.Any(port => PortRules.CarriesText(port.Type) && !variablePorts.Contains(port.Name.Value)),
            "Forgejo 节点的 Text 输入必须是字段变量端口。");

        Reject(node.Outputs.Count != 1, "Forgejo 节点必须声明一个输出端口，API 返回写入该端口。");
        Reject(node.Spec?.MaxExecutions is { } limit && limit < 1, "MaxExecutions 必须是正整数。");
    }
}
