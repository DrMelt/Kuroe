using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Forgejo.Tests;

/// <summary>Forgejo 节点类型形状与规则。</summary>
public sealed class ForgejoNodeTypeTests
{
    private const string FlowName = "测试";
    private const string Label = "同步";

    private static readonly ForgejoNodeParameters Parameters = new()
    {
        Operation = ForgejoOperation.GetRepository,
        Owner = "acme",
        Repository = "app",
    };

    private static readonly ForgejoNodeType Node = new(Parameters);

    [Fact(DisplayName = "节点名称与形状")]
    public void NameAndShape()
    {
        Assert.Equal("Forgejo", ForgejoNodeTypes.Name.Value);
        Assert.True(Node.Shape.DispatchesExecutions);
        Assert.False(Node.Shape.Organizes);
        Assert.Equal([PortTypes.Text, PortTypes.Signal], Node.Shape.InputTypes);
        Assert.Equal([PortTypes.Text], Node.Shape.OutputTypes);
    }

    [Fact(DisplayName = "合法 Forgejo 节点通过校验")]
    public void ValidNodePasses()
    {
        NodeSpec node = NodeSpec(
            [new InputPort(new PortName("触发"), PortTypes.Signal)],
            [new Port(new PortName("结果"), PortTypes.Text)]);

        Assert.Empty(Failures(node));
    }

    [Fact(DisplayName = "缺少 Signal 触发被拒绝")]
    public void MissingSignalTriggerIsRejected()
    {
        NodeSpec node = NodeSpec([], [new Port(new PortName("结果"), PortTypes.Text)]);

        AssertErrorsContain(Failures(node), ExpectedError.Node(FlowName, Label, "Forgejo 节点必须声明至少一个 Signal 输入端口作为触发。"));
    }

    [Fact(DisplayName = "多个输出被拒绝")]
    public void MultipleOutputsAreRejected()
    {
        NodeSpec node = NodeSpec(
            [new InputPort(new PortName("触发"), PortTypes.Signal)],
            [
                new Port(new PortName("一"), PortTypes.Text),
                new Port(new PortName("二"), PortTypes.Text),
            ]);

        AssertErrorsContain(Failures(node), ExpectedError.Node(FlowName, Label, "Forgejo 节点必须声明一个输出端口，API 返回写入该端口。"));
    }

    private static IReadOnlyList<ErrorOr.Error> Failures(NodeSpec node)
    {
        NodeValidationErrors failures = NodeValidationErrors.Flow(FlowName, Label);
        Node.Validate(node, failures.Scope, failures.Add);
        return failures.Errors;
    }

    private static NodeSpec NodeSpec(InputPort[] inputs, Port[] outputs) => new()
    {
        Label = new NodeLabel(Label),
        Type = Node,
        Spec = new ExecutableSpec(),
        Inputs = inputs,
        Outputs = outputs,
    };
}
