using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Nodes;
using Kuroe.FlowDescription.Definition.Contract.Tests.Support;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Nodes;

/// <summary>节点声明：生效类型只对展开后的节点树可取，执行方式有缺省值。</summary>
public sealed class NodeSpecTests
{
    [Fact(DisplayName = "生效种类返回声明的种类")]
    public void EffectiveKindReturnsTheDeclaredKind()
    {
        NodeSpec node = new() { Label = new NodeLabel("实施"), Type = Typed("Executable") };

        Assert.Equal(new NodeKind("Executable"), node.EffectiveKind);
    }

    [Fact(DisplayName = "引用节点取生效种类失败并带节点标签")]
    public void EffectiveKindOnAReferenceNodeFailsWithTheNodeLabel()
    {
        NodeSpec reference = new() { Label = new NodeLabel("复用"), Use = new NodeName("实施") };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => reference.EffectiveKind);

        Assert.Contains("复用", error.Message);
    }

    [Fact(DisplayName = "节点默认值为空")]
    public void NodeDefaultsStayEmpty()
    {
        NodeSpec node = new() { Label = new NodeLabel("实施"), Type = Typed("Executable") };

        Assert.Empty(node.Inputs);
        Assert.Empty(node.From);
        Assert.Empty(node.Outputs);
        Assert.Null(node.Use);
        Assert.Null(node.Spec);
        Assert.Null(node.Nodes);
    }

    [Fact(DisplayName = "种类来自类型实例")]
    public void KindComesFromTheTypeInstance() =>
        Assert.Equal(new NodeKind("Executable"), new NodeSpec { Label = new NodeLabel("实施"), Type = Typed("Executable") }.Kind);

    [Fact(DisplayName = "执行节点默认没有执行上限")]
    public void ExecutableDefaultsWithoutLimit()
    {
        ExecutableSpec execution = new();

        Assert.Null(execution.MaxExecutions);
    }

    private static StubNodeType Typed(string kind) => new(new NodeKind(kind));
}
