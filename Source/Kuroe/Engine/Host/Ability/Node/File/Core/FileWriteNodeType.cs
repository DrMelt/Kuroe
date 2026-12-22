using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Host.Ability.Node.File;

/// <summary>文件写入节点类型：按路径变量解析路径，把唯一的内容 <see cref="PortTypes.Text"/> 输入写入文件，写入内容作为产出。</summary>
public sealed class FileWriteNodeType(FileExecutionParameters? parameters)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public FileExecutionParameters? Parameters { get; } = parameters;

    /// <summary>类型名。</summary>
    public NodeKind Kind => FileWriteNodeTypes.Name;

    /// <summary>本类型的执行器身份，与本类型执行器绑定给出的身份一致。</summary>
    public ExecutorIdentity Executor => FileExecutionReports.WriteExecutor;

    /// <summary>文件写入节点类型的静态形状。</summary>
    public NodeTypeShape Shape => FileWriteNodeTypes.Shape;

    /// <summary>写入内容由执行器直接产出。</summary>
    public NodeOutputOrigin OutputOrigin(Port port) => NodeOutputOrigin.Executor;

    /// <summary>文件写入节点的类型规则：一个内容 <see cref="PortTypes.Text"/> 输入加若干路径变量 <see cref="PortTypes.Text"/> 输入，输出可选，不接受执行方式。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        void Reject(bool condition, string message)
        {
            if (condition)
            {
                fail(scope.Node(node.Label.Value, message));
            }
        }

        IReadOnlySet<string> variablePorts = FilePathVariables.Validate(node, Parameters, message =>
            fail(scope.Node(node.Label.Value, message)));
        Reject(node.Inputs.Count(port => PortRules.CarriesText(port.Type) && !variablePorts.Contains(port.Name.Value)) != 1,
            "文件写入节点必须声明一个 Text 输入端口，写入内容取自它。");

        Reject(node.Outputs.Count > 1, "文件写入节点最多声明一个输出端口。");
        Reject(node.Spec?.MaxExecutions is { } limit && limit < 1, "MaxExecutions 必须是正整数。");
    }
}
