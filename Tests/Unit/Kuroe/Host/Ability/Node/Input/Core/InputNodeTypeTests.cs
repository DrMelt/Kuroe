using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Input.Tests;

/// <summary>输入节点类型的形状与类型规则：启动执行后等待回答，只以用户回答为产出。</summary>
public sealed class InputNodeTypeTests
{
    private const string FlowName = "测试";
    private const string NodeLabel = "收话";

    private static readonly InputNodeType NodeType = new(null);

    [Fact(DisplayName = "输入节点名称是文件书写的种类")]
    public void NameIsTheKindWrittenInFiles()
    {
        Assert.Equal("Input", InputNodeTypes.Name.Value);
        Assert.Equal(InputNodeTypes.Name, NodeType.Kind);
    }

    [Fact(DisplayName = "输入类型创建把声明保留在实例上")]
    public void CreateKeepsTheDeclarationOnTheInstance()
    {
        INodeType type = InputNodeTypes.Create(new InputParameters { Question = "要做什么" });

        Assert.Equal(InputNodeTypes.Name, type.Kind);
        Assert.Equal("要做什么", Assert.IsType<InputNodeType>(type).Parameters?.Question);
    }

    [Fact(DisplayName = "形状派发执行并等待输入")]
    public void ShapeDispatchesExecutionAndWaitsForInput()
    {
        NodeTypeShape shape = NodeType.Shape;

        Assert.True(shape.DispatchesExecutions);
        Assert.True(shape.AwaitsExternalInput);
        Assert.False(shape.Organizes);
        Assert.IsType<OutputDeclaration.Declared>(shape.Outputs);
        Assert.True(shape.StartsUnaided);
        Assert.Equal([PortTypes.Text, PortTypes.Signal], shape.InputTypes);
        Assert.Equal([PortTypes.Text], shape.OutputTypes);
    }

    [Fact(DisplayName = "输入输出由执行器产出")]
    public void OutputsAreProducedByTheExecutor()
    {
        Assert.Equal(NodeOutputOrigin.Executor, NodeType.OutputOrigin(new Port(new PortName("回答"), PortTypes.Text)));
        Assert.Equal(NodeOutputOrigin.Executor, NodeType.OutputOrigin(new Port(new PortName("完成"), PortTypes.Signal)));
    }

    [Fact(DisplayName = "普通等待节点通过")]
    public void PlainWaitingNodePasses() =>
        Assert.Empty(Failures(Node()));

    [Fact(DisplayName = "多于一个输出端口被拒绝")]
    public void MoreThanOneOutputPortIsRejected()
    {
        NodeSpec node = Node() with
        {
            Outputs =
            [
                new Port(new PortName("一"), PortTypes.Text),
                new Port(new PortName("二"), PortTypes.Text),
            ],
        };

        AssertErrors(
            Failures(node),
            ExpectedError.Node(FlowName, NodeLabel, "输入节点最多声明一个输出端口，回答写入该端口。"));
    }

    private static IReadOnlyList<Error> Failures(NodeSpec node)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);
        NodeType.Validate(node, errors.Scope, errors.Add);

        return errors.Errors;
    }

    private static NodeSpec Node(ExecutableSpec? spec = null) => new()
    {
        Label = new NodeLabel(NodeLabel),
        Type = InputNodeTypes.Create(null),
        Spec = spec ?? new ExecutableSpec(),
    };
}
