using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Tests.Support;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Validation;

/// <summary>节点接口规则：端口类型落在类型值域，静态端口不能声明为动态输入，默认值只用于派发执行的 Text 输入。</summary>
public sealed class NodeSpecRulesInterfaceTests
{
    private const string FlowName = "测试";

    private static readonly PortName Input = new("输入");

    [Fact(DisplayName = "形状之外的输入端口类型被拒绝")]
    public void InputPortTypeOutsideTheShapeIsRejected()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(new PortName("背景"), PortTypes.Context)],
        };

        AssertErrors(
            Errors(node, Shape(input: [PortTypes.Text])),
            ExpectedError.Node(FlowName, node.Label.Value, "输入端口 背景 的类型只能是 Text。"));
    }

    [Fact(DisplayName = "未知形状跳过端口类型域检查")]
    public void UnknownShapeSkipsPortTypeDomain()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(new PortName("背景"), PortTypes.Context)],
        };

        Assert.Empty(Errors(node, shape: null));
    }

    [Fact(DisplayName = "上下文输入上的默认值被拒绝")]
    public void DefaultValueIsRejectedOnContextInput()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(new PortName("背景"), PortTypes.Context, null, "默认")],
        };

        AssertErrors(
            Errors(node, Shape()),
            ExpectedError.Node(FlowName, node.Label.Value, "输入端口 背景 的默认值只用于 Text 输入端口。"));
    }

    [Fact(DisplayName = "文本语义的自定义端口类型可以使用默认值")]
    public void DefaultValueIsAcceptedOnCustomTextSemanticPort()
    {
        PortType audit = PortType.Create("Audit", PortSemantics.Text, PortMode.Plain, PortMode.Plain);
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input, audit, defaultValue: "默认")],
        };

        Assert.Empty(Errors(node, Shape(input: [audit])));
    }

    [Fact(DisplayName = "容器静态输入不能声明默认值")]
    public void ContainerStaticInputCannotDeclareADefault()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Type = new TestNodeType(new NodeKind("Container"), new NodeTypeShape
            {
                Organizes = true,
                InputTypes = [PortTypes.Text],
            }),
            Inputs = [new InputPort(Input, PortTypes.Text, defaultValue: "固定值")],
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
        };

        AssertErrors(
            Errors(node, node.Type?.Shape),
            ExpectedError.Node(FlowName, node.Label.Value, "容器输入端口 输入 不能声明默认值，值由引用处的绑定或 From 提供。"));
    }

    [Fact(DisplayName = "容器输入可以声明触发")]
    public void ContainerInputCanDeclareTrigger()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Type = new TestNodeType(new NodeKind("Container"), new NodeTypeShape
            {
                Organizes = true,
                InputTypes = [PortTypes.Text, PortTypes.Signal],
            }),
            Inputs = [new InputPort(Input, PortTypes.Signal, optional: true)],
            Forwarding = new Dictionary<PortName, ForwardMode> { [Input] = ForwardMode.Signal },
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
        };

        Assert.Empty(Errors(node, node.Type?.Shape));
    }

    [Fact(DisplayName = "带值的动态输出被拒绝")]
    public void DynamicOutputWithValueIsRejected()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = TestNodeTypes.PlainExecutable,
            Spec = new ExecutableSpec(),
            Outputs = [new Port(new PortName("输出"), PortTypes.Text, value: "固定")],
        };

        AssertErrors(
            Errors(node, node.Type?.Shape),
            ExpectedError.Node(FlowName, node.Label.Value, "动态输出端口 输出 不能写 Value。"));
    }

    [Fact(DisplayName = "容器动态输出没有发布配置被拒绝")]
    public void ContainerDynamicOutputWithoutPublishIsRejected()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Type = new TestNodeType(new NodeKind("Container"), new NodeTypeShape
            {
                Organizes = true,
                OutputTypes = [PortTypes.Text],
            }),
            Outputs = [new Port(new PortName("结果"), PortTypes.Text)],
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
        };

        AssertErrors(
            Errors(node, node.Type?.Shape),
            ExpectedError.Node(FlowName, node.Label.Value, "容器输出端口 结果 没有来源，写 Publish.Sources。"));
    }

    [Fact(DisplayName = "执行节点不能声明发布配置")]
    public void ExecutableCannotDeclarePublish()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = TestNodeTypes.PlainExecutable,
            Spec = new ExecutableSpec(),
            Publish = new NodePublish(null, new Dictionary<PortName, PortRef>()),
        };

        AssertErrors(
            Errors(node, node.Type?.Shape),
            ExpectedError.Node(FlowName, node.Label.Value, "执行节点不能声明 Publish，发布配置只属于容器。"));
    }

    [Fact(DisplayName = "静态输入接受非文本类型")]
    public void StaticInputAcceptsNonTextTypes()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = new TestNodeType(new NodeKind("Executable"), new NodeTypeShape
            {
                DispatchesExecutions = true,
                InputTypes = [PortTypes.Text, PortTypes.Context],
                OutputTypes = [PortTypes.Text],
            }),
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input, PortTypes.Context)],
            Outputs = [new Port(new PortName("输出"), PortTypes.Text, value: "固定", mode: PortMode.Constant)],
        };

        Assert.Empty(Errors(node, node.Type?.Shape));
    }

    [Fact(DisplayName = "输出端口模式必须被其类型支持")]
    public void PortModeMustBeSupportedByItsType()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = new TestNodeType(new NodeKind("Executable"), new NodeTypeShape
            {
                DispatchesExecutions = true,
                InputTypes = [PortTypes.Context],
                OutputTypes = [PortTypes.Context],
            }),
            Spec = new ExecutableSpec(),
            Outputs = [new Port(new PortName("输出"), PortTypes.Context, mode: PortMode.Trigger)],
        };

        AssertErrors(
            Errors(node, node.Type?.Shape),
            ExpectedError.Node(FlowName, node.Label.Value, "输出端口 输出 的类型 Context 不支持模式 Trigger。"));
    }

    [Fact(DisplayName = "给定输出类型不需要声明的类型范围")]
    public void GivenOutputTypesDoNotNeedADeclaredTypeRange()
    {
        NodeTypeShape shape = new()
        {
            DispatchesExecutions = true,
            InputTypes = [PortTypes.Text],
            Outputs = new OutputDeclaration.Given([new Port(new PortName("输出"), PortTypes.Signal)]),
        };
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Outputs = [new Port(new PortName("输出"), PortTypes.Signal)],
        };

        Assert.Empty(Errors(node, shape));
    }

    [Fact(DisplayName = "给定输出端口必须匹配类型端口")]
    public void GivenOutputPortsMustMatchTheTypePorts()
    {
        NodeTypeShape shape = new()
        {
            DispatchesExecutions = true,
            InputTypes = [PortTypes.Text],
            Outputs = new OutputDeclaration.Given([new Port(new PortName("输出"), PortTypes.Text)]),
        };
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Outputs = [new Port(new PortName("其他"), PortTypes.Text)],
        };

        AssertErrors(
            Errors(node, shape),
            ExpectedError.Node(FlowName, node.Label.Value, "输出端口必须与类型给出的端口一致。"));
    }

    [Fact(DisplayName = "含 at 符号的给定输出端口名被拒绝")]
    public void GivenOutputPortNameWithAtIsRejected()
    {
        NodeTypeShape shape = new()
        {
            DispatchesExecutions = true,
            InputTypes = [PortTypes.Text],
            Outputs = new OutputDeclaration.Given([new Port(new PortName("一@二"), PortTypes.Text)]),
        };
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Outputs = [new Port(new PortName("一@二"), PortTypes.Text)],
        };

        AssertErrors(
            Errors(node, shape),
            ExpectedError.Node(FlowName, node.Label.Value, "输出端口名 一@二 不能含 @。"));
    }

    private static NodeTypeShape Shape(IReadOnlyList<PortType>? input = null) => new()
    {
        DispatchesExecutions = true,
        InputTypes = input ?? [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
    };

    private static IReadOnlyList<Error> Errors(NodeSpec node, NodeTypeShape? shape)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, node.Label.Value);
        node.CheckInterface(shape, errors.Fail);

        return errors.Errors;
    }
}
