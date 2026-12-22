using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Approval.Tests;

/// <summary>审批节点类型的形状与类型规则：启动执行后等待批准，对外端口由输入端口派生，放行后放出停驻时的取值。</summary>
public sealed class ApprovalNodeTypeTests
{
    private const string FlowName = "测试";
    private const string NodeLabel = "把关";

    private static readonly ApprovalNodeType NodeType = new(null);

    [Fact(DisplayName = "审批节点名称是文件书写的种类")]
    public void NameIsTheKindWrittenInFiles()
    {
        Assert.Equal("Approval", ApprovalNodeTypes.Name.Value);
        Assert.Equal(ApprovalNodeTypes.Name, NodeType.Kind);
    }

    [Fact(DisplayName = "审批类型创建把声明保留在实例上")]
    public void CreateKeepsTheDeclarationOnTheInstance()
    {
        INodeType type = ApprovalNodeTypes.Create(new ApprovalParameters { Question = "确认计划" });

        Assert.Equal(ApprovalNodeTypes.Name, type.Kind);
        Assert.Equal("确认计划", Assert.IsType<ApprovalNodeType>(type).Parameters?.Question);
    }

    [Fact(DisplayName = "形状推导端口并派发执行")]
    public void ShapeDerivesItsPortsAndDispatchesExecution()
    {
        NodeTypeShape shape = NodeType.Shape;

        Assert.True(shape.DispatchesExecutions);
        Assert.True(shape.AwaitsExternalInput);
        Assert.False(shape.Organizes);
        Assert.False(shape.StartsUnaided);
        Assert.IsType<OutputDeclaration.DerivedFromInputs>(shape.Outputs);
        Assert.Equal([PortTypes.Text, PortTypes.Context, PortTypes.Signal], shape.InputTypes);
        Assert.Equal([PortTypes.Text, PortTypes.Context, PortTypes.Signal], shape.OutputTypes);
    }

    [Fact(DisplayName = "含内容端口的节点通过")]
    public void NodeWithContentPortPasses() =>
        Assert.Empty(Failures(Node([new InputPort(new PortName("计划"), PortTypes.Text)])));

    [Fact(DisplayName = "没有输入端口的节点被拒绝")]
    public void NodeWithoutInputPortIsRejected() =>
        AssertErrors(
            Failures(Node()),
            ExpectedError.Node(FlowName, NodeLabel, "审批节点必须声明输入端口，对外端口取自身输入端口。"));

    [Fact(DisplayName = "第二个上下文输入端口被拒绝")]
    public void SecondContextInputPortIsRejected() =>
        AssertErrors(
            Failures(Node(
            [
                new InputPort(new PortName("一"), PortTypes.Context),
                new InputPort(new PortName("二"), PortTypes.Context),
            ])),
            ExpectedError.Node(FlowName, NodeLabel, "审批节点至多声明一个 Context 输入端口。"));

    [Fact(DisplayName = "执行配置被拒绝")]
    public void ExecutionConfigIsRejected()
    {
        NodeSpec node = Node([new InputPort(new PortName("计划"), PortTypes.Text)]) with
        {
            MaxExecutions = 3,
        };

        AssertErrors(
            Failures(node),
            ExpectedError.Node(FlowName, NodeLabel, "审批节点不能声明 MaxExecutions。"));
    }

    private static IReadOnlyList<Error> Failures(NodeSpec node)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);
        NodeType.Validate(node, errors.Scope, errors.Add);

        return errors.Errors;
    }

    private static NodeSpec Node(IReadOnlyList<InputPort>? inputs = null) => new()
    {
        Label = new NodeLabel(NodeLabel),
        Type = ApprovalNodeTypes.Create(null),
        Inputs = inputs ?? [],
        Spec = new ExecutableSpec(),
    };
}
