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

/// <summary>节点输入绑定规则：绑定目标是已声明的静态输入端口，静态输入有绑定或默认值。</summary>
public sealed class NodeSpecRulesBindingsTests
{
    private const string FlowName = "测试";

    private static readonly PortName Input = new("输入");
    private static readonly PortName Output = new("输出");

    [Fact(DisplayName = "执行节点绑定目标是已声明输入")]
    public void ExecutableBindingTargetIsADeclaredInput()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input)],
            Bindings = new Dictionary<PortName, PortRef>
            {
                [Input] = PortRef.Named(new NodeLabel("来源"), Output),
            },
        };

        Assert.Empty(Errors(node, node.CheckBindings));
    }

    [Fact(DisplayName = "静态输入要求绑定或默认值")]
    public void StaticInputRequiresABindingOrDefault()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input)],
        };

        AssertErrors(
            Errors(node, fail => node.CheckBindingCoverage(node.DeclaredInputs, container: false, fail)),
            ExpectedError.Node(FlowName, node.Label.Value, "输入端口 输入 没有来源。"));
    }

    [Fact(DisplayName = "静态输入接受默认值")]
    public void StaticInputAcceptsADefault()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("实施")) with
        {
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Input, defaultValue: "固定值")],
        };

        Assert.Empty(Errors(node, fail => node.CheckBindingCoverage(node.DeclaredInputs, container: false, fail)));
    }

    [Fact(DisplayName = "容器静态输入要求绑定")]
    public void ContainerStaticInputRequiresBinding()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Nodes = [NodeSpec.Define(new NodeName("成员"))],
            Inputs = [new InputPort(Input)],
        };

        AssertErrors(
            Errors(node, fail => node.CheckBindingCoverage(node.DeclaredInputs, container: true, fail)),
            ExpectedError.Node(FlowName, node.Label.Value, "输入端口 输入 没有来源。"));
    }

    private static IReadOnlyList<Error> Errors(NodeSpec node, Action<ValidationMessageHandler> check)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, node.Label.Value);
        check(errors.Fail);

        return errors.Errors;
    }
}
