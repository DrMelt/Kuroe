using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Validation;

/// <summary>From 接线规则：动态输入由 From 覆盖，容器只有一组。</summary>
public sealed class NodeSpecRulesFromTests
{
    private const string FlowName = "测试";

    private static readonly PortName Input = new("输入");
    private static readonly PortName Output = new("输出");

    [Fact(DisplayName = "容器动态输入要求来源")]
    public void ContainerDynamicInputRequiresFrom()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
            Inputs = [new InputPort(Input)],
        };

        AssertErrors(
            Errors(node),
            ExpectedError.Node(FlowName, node.Label.Value, "容器声明输入端口时必须给出一组 From。"));
    }

    [Fact(DisplayName = "容器动态输入接受一个来源组")]
    public void ContainerAcceptsOneFromGroupForDynamicInputs()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
            Inputs = [new InputPort(Input)],
            From = [new FromGroup([new FromLink(Input, PortRef.Named(new NodeLabel("来源"), Output))])],
        };

        Assert.Empty(Errors(node));
    }

    [Fact(DisplayName = "容器拒绝多个来源组")]
    public void ContainerRejectsMultipleFromGroups()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
            Inputs = [new InputPort(Input)],
            From =
            [
                new FromGroup([new FromLink(Input, PortRef.Named(new NodeLabel("一"), Output))]),
                new FromGroup([new FromLink(Input, PortRef.Named(new NodeLabel("二"), Output))]),
            ],
        };

        AssertErrors(
            Errors(node),
            ExpectedError.Node(
                FlowName,
                node.Label.Value,
                "容器只能写一组 From，成员经 @端口 读取的传入来源必须唯一。"));
    }

    [Fact(DisplayName = "执行组可以省略控制输入")]
    public void ExecutableGroupMayOmitControlInput()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input), new InputPort(new PortName("触发"), PortTypes.Signal, optional: true)],
            From = [new FromGroup([new FromLink(Input, PortRef.Named(new NodeLabel("来源"), Output))])],
        };

        Assert.Empty(Errors(node));
    }

    [Fact(DisplayName = "执行动态控制输入仍要求来源")]
    public void ExecutableDynamicControlInputStillRequiresFrom()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(new PortName("触发"), PortTypes.Signal)],
        };

        AssertErrors(
            Errors(node),
            ExpectedError.Node(FlowName, node.Label.Value, "输入端口没有绑定与默认值时必须给出一组 From 启动条件。"));
    }

    private static IReadOnlyList<Error> Errors(NodeSpec node)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, node.Label.Value);
        node.CheckFrom(errors.Fail);

        return errors.Errors;
    }
}
