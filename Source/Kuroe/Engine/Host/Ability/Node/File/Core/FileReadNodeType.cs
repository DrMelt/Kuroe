using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Host.Ability.Node.File;

/// <summary>文件读取节点类型：按路径变量解析路径并读取文件内容，内容作为产出写入唯一的输出端口。</summary>
public sealed class FileReadNodeType(FileExecutionParameters? parameters)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public FileExecutionParameters? Parameters { get; } = parameters;

    /// <summary>类型名。</summary>
    public NodeKind Kind => FileReadNodeTypes.Name;

    /// <summary>本类型的执行器身份，与本类型执行器绑定给出的身份一致。</summary>
    public ExecutorIdentity Executor => FileExecutionReports.ReadExecutor;

    /// <summary>文件读取节点类型的静态形状。</summary>
    public NodeTypeShape Shape => FileReadNodeTypes.Shape;

    /// <summary>读取内容由执行器直接产出。</summary>
    public NodeOutputOrigin OutputOrigin(Port port) => NodeOutputOrigin.Executor;

    /// <summary>文件读取节点的类型规则：Path 的变量映射给出路径，其余输入只作触发，输出只承载读取内容，不接受执行方式。</summary>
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
            "文件读取节点必须声明至少一个 Signal 输入端口作为触发。");

        IReadOnlySet<string> variablePorts = FilePathVariables.Validate(node, Parameters, message =>
            fail(scope.Node(node.Label.Value, message)));
        Reject(node.Inputs.Any(port => PortRules.CarriesText(port.Type) && !variablePorts.Contains(port.Name.Value)),
            "文件读取节点的 Text 输入必须是路径变量端口。");

        Reject(node.Outputs.Count != 1, "文件读取节点必须声明一个输出端口，读取内容写入该端口。");
        Reject(node.Spec?.MaxExecutions is { } limit && limit < 1, "MaxExecutions 必须是正整数。");
    }
}
