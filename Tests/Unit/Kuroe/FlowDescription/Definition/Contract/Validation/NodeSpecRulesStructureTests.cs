using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Tests.Support;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Validation;

/// <summary>节点结构规则：容器与执行节点的结构互斥。</summary>
public sealed class NodeSpecRulesStructureTests
{
    private const string FlowName = "测试";

    [Fact(DisplayName = "容器形状要求子节点")]
    public void ContainerShapeRequiresChildren()
    {
        NodeSpec node = Container();

        AssertErrors(
            Errors(node, NodeRuleContext.FlowDefinition),
            ExpectedError.Node(FlowName, node.Label.Value, "容器节点必须声明子节点。"));
    }

    [Fact(DisplayName = "容器不能声明执行配置")]
    public void ContainerCannotDeclareExecutionConfig()
    {
        NodeSpec node = Container() with
        {
            Nodes = [Member()],
            Spec = new ExecutableSpec(),
        };

        AssertErrors(
            Errors(node, NodeRuleContext.FlowDefinition),
            ExpectedError.Node(FlowName, node.Label.Value, "容器不能同时声明执行配置。"));
    }

    [Fact(DisplayName = "执行节点不能声明子节点")]
    public void ExecutionNodeCannotDeclareChildren()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = Executable(),
            Nodes = [Member()],
        };

        AssertErrors(
            Errors(node, NodeRuleContext.FlowDefinition),
            ExpectedError.Node(FlowName, node.Label.Value, "Executable 节点不能声明子节点，子节点只属于容器。"));
    }

    [Fact(DisplayName = "库执行节点要求执行配置")]
    public void LibraryExecutionNodeRequiresExecutionConfig()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = Executable(),
        };

        AssertErrors(
            Errors(node, NodeRuleContext.LibraryDefinition),
            ExpectedError.Library(node.Label.Value, "节点必须声明执行配置。"));
    }

    [Fact(DisplayName = "流程执行节点可以不写配置")]
    public void FlowExecutionNodeWithoutConfigIsAllowed()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = Executable(),
        };

        Assert.Empty(Errors(node, NodeRuleContext.FlowDefinition));
    }

    private static NodeSpec Container() => NodeSpec.Define(new NodeName("组")) with
    {
        Type = new TestNodeType(new NodeKind("Container"), new NodeTypeShape { Organizes = true }),
    };

    private static NodeSpec Member() => NodeSpec.Define(new NodeName("成员")) with
    {
        Type = Executable(),
        Spec = new ExecutableSpec(),
    };

    private static TestNodeType Executable() => new(new NodeKind("Executable"), new NodeTypeShape
    {
        DispatchesExecutions = true,
        InputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
    });

    private static IReadOnlyList<Error> Errors(NodeSpec node, NodeRuleContext context)
    {
        NodeValidationErrors errors = context == NodeRuleContext.LibraryDefinition
            ? NodeValidationErrors.Library(node.Label.Value)
            : NodeValidationErrors.Flow(FlowName, node.Label.Value);
        node.CheckStructure(node.Type?.Shape, context, errors.Fail);

        return errors.Errors;
    }
}
