using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.TestSupport;

/// <summary>测试用的执行节点类型：派发执行，端口取值域与执行节点一致，不接受任何类型专属声明。</summary>
public sealed class TestExecutableNodeType(bool withContractInput = true)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>类型名。</summary>
    public NodeKind Kind => TestNodeTypes.ExecutableKind;

    /// <summary>本类型的执行器身份，与测试能力映射给出的绑定身份一致。</summary>
    public ExecutorIdentity Executor => TestNodeCapabilities.Executor;

    /// <summary>测试执行节点使用的静态输入端口名。</summary>
    public static PortName StaticPort { get; } = new("静态值");

    /// <summary>测试执行节点类型不预置输入端口，端口由节点声明给出。</summary>
    public NodeTypeShape Shape { get; } = new()
    {
        DispatchesExecutions = true,
        ContractInputs = withContractInput
            ? [new InputPort(StaticPort, PortTypes.Text, "测试静态输入。", "执行者")]
            : [],
        InputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
    };

    /// <summary>替身的类型规则：执行上限必须是正整数，覆盖类型规则经节点作用域报出的路径。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        if (node.Spec?.MaxExecutions is { } limit && limit < 1)
        {
            fail(scope.Node(node.Label.Value, "MaxExecutions 必须是正整数。"));
        }
    }
}
