using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Validation;

/// <summary>节点标识规则：路径分隔符与定义标签。</summary>
public sealed class NodeSpecRulesIdentityTests
{
    private const string FlowName = "测试";

    [Fact(DisplayName = "开始可作为定义名")]
    public void StartNameIsAllowedAsADefinitionName()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("Start"));

        Assert.Empty(Errors(node, NodeRuleContext.LibraryDefinition));
    }

    [Fact(DisplayName = "引用上可以使用开始标签")]
    public void StartLabelIsAllowedOnAReference()
    {
        NodeSpec node = NodeSpec.Reference(new NodeLabel("Start"), new NodeName("定义"));

        Assert.Empty(Errors(node, NodeRuleContext.Reference));
    }

    [Fact(DisplayName = "端口分隔符被拒绝")]
    public void PortSeparatorIsRejected()
    {
        NodeSpec node = NodeSpec.Reference(new NodeLabel("一@二"), new NodeName("定义"));

        AssertErrors(
            Errors(node, NodeRuleContext.Reference),
            ExpectedError.Node(FlowName, node.Label.Value, "节点标签不能含 @，@ 是端口引用的分隔符。"));
    }

    [Fact(DisplayName = "定义标签必须与节点名一致")]
    public void DefinitionLabelMustMatchTheNodeName()
    {
        NodeSpec node = new() { Name = new NodeName("一"), Label = new NodeLabel("二") };

        AssertErrors(
            Errors(node, NodeRuleContext.FlowDefinition),
            ExpectedError.Node(FlowName, node.Label.Value, "定义条目的标签取节点名 一 的文本，不能另写标识。"));
    }

    [Fact(DisplayName = "合法定义没有身份错误")]
    public void ValidDefinitionHasNoIdentityError()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施"));

        Assert.Empty(Errors(node, NodeRuleContext.FlowDefinition));
    }

    /// <summary>按作用域检查节点标识，错误经节点作用域组装成带定位的错误。</summary>
    private static IReadOnlyList<Error> Errors(NodeSpec node, NodeRuleContext context)
    {
        NodeValidationErrors errors = context == NodeRuleContext.LibraryDefinition
            ? NodeValidationErrors.Library(node.Label.Value)
            : NodeValidationErrors.Flow(FlowName, node.Label.Value);
        node.CheckIdentity(context, errors.Fail);

        return errors.Errors;
    }
}
