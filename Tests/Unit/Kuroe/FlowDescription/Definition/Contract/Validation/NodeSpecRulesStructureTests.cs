using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Tests.Support;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Validation;

/// <summary>节点结构规则：容器与执行节点的结构互斥。</summary>
public sealed class NodeSpecRulesStructureTests
{
    [Fact(DisplayName = "容器形状要求子节点")]
    public void ContainerShapeRequiresChildren()
    {
        NodeSpec node = Container();

        Assert.Equal(["容器节点必须声明子节点。"], Errors(node, NodeRuleContext.FlowDefinition));
    }

    [Fact(DisplayName = "容器不能声明执行配置")]
    public void ContainerCannotDeclareExecutionConfig()
    {
        NodeSpec node = Container() with
        {
            Nodes = [Member()],
            Spec = new ExecutableSpec(),
        };

        Assert.Equal(["容器不能同时声明执行配置。"], Errors(node, NodeRuleContext.FlowDefinition));
    }

    [Fact(DisplayName = "执行节点不能声明子节点")]
    public void ExecutionNodeCannotDeclareChildren()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = Executable(),
            Nodes = [Member()],
        };

        Assert.Equal(
            ["Executable 节点不能声明子节点，子节点只属于容器。"],
            Errors(node, NodeRuleContext.FlowDefinition));
    }

    [Fact(DisplayName = "库执行节点要求执行配置")]
    public void LibraryExecutionNodeRequiresExecutionConfig()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Type = Executable(),
        };

        Assert.Equal(["节点必须声明执行配置。"], Errors(node, NodeRuleContext.LibraryDefinition));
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

    private static List<string> Errors(NodeSpec node, NodeRuleContext context)
    {
        List<string> errors = [];
        node.CheckStructure(node.Type?.Shape, context, errors.Add);

        return errors;
    }
}