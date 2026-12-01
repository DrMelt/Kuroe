using Kuroe.FlowDescription.Definition.Shared.Validation;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Shared.Tests.Validation;

/// <summary>From 接线规则：动态输入由 From 覆盖，容器只有一组。</summary>
public sealed class NodeSpecRulesFromTests
{
    private static readonly PortName Input = new("输入");
    private static readonly PortName Output = new("输出");

    [Fact(DisplayName = "容器动态输入要求来源")]
    public void Container_dynamic_input_requires_from()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
            Inputs = [new InputPort(Input)],
        };

        Assert.Equal(
            ["容器声明输入端口时必须给出一组 From。"],
            Errors(fail => node.CheckFrom(fail)));
    }

    [Fact(DisplayName = "容器动态输入接受一个来源组")]
    public void Container_accepts_one_from_group_for_dynamic_inputs()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
            Inputs = [new InputPort(Input)],
            From = [new FromGroup([new FromLink(Input, PortRef.Named(new NodeLabel("来源"), Output))])],
        };

        Assert.Empty(Errors(fail => node.CheckFrom(fail)));
    }

    [Fact(DisplayName = "容器拒绝多个来源组")]
    public void Container_rejects_multiple_from_groups()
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

        Assert.Contains(
            "容器只能写一组 From",
            Errors(fail => node.CheckFrom(fail)).Single());
    }

    [Fact(DisplayName = "执行组可以省略控制输入")]
    public void Executable_group_may_omit_control_input()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input), new InputPort(new PortName("触发"), PortTypes.Signal, role: InputRole.Control)],
            From = [new FromGroup([new FromLink(Input, PortRef.Named(new NodeLabel("来源"), Output))])],
        };

        Assert.Empty(Errors(fail => node.CheckFrom(fail)));
    }

    [Fact(DisplayName = "执行动态控制输入仍要求来源")]
    public void Executable_dynamic_control_input_still_requires_from()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(new PortName("触发"), PortTypes.Signal)],
        };

        Assert.Equal(
            ["输入端口没有绑定与默认值时必须给出一组 From 启动条件。"],
            Errors(fail => node.CheckFrom(fail)));
    }

    private static List<string> Errors(Action<ValidationMessageHandler> check)
    {
        List<string> errors = [];
        check(errors.Add);

        return errors;
    }
}
