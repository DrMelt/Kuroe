using Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Xunit;

namespace Kuroe.Flow.Graph.Shared.Tests.RuntimeGraph.Nodes;

/// <summary>容器实例标识的父实例、容器路径与序号。</summary>
public sealed class InstanceIdTests
{
    [Fact(DisplayName = "根实例没有父实例与容器路径")]
    public void Root_has_no_parent_or_container()
    {
        Assert.True(InstanceId.Root.IsRoot);
        Assert.Null(InstanceId.Root.Parent);
        Assert.Null(InstanceId.Root.ContainerPath);
        Assert.Equal(0, InstanceId.Root.Sequence);
        Assert.Equal("root", InstanceId.Root.Text);
    }

    [Fact(DisplayName = "子实例保留父实例、容器路径与序号")]
    public void Child_keeps_parent_container_and_sequence()
    {
        InstanceId id = InstanceId.Root.Child(NodePath.Of("整体", "组"), 2);

        Assert.False(id.IsRoot);
        Assert.Equal(InstanceId.Root, id.Parent);
        Assert.Equal("整体/组", id.ContainerPath?.Value);
        Assert.Equal(2, id.Sequence);
        Assert.Equal("root/整体/组#2", id.Text);
    }

    [Fact(DisplayName = "多层实例保留父实例链")]
    public void Nested_instance_keeps_the_parent_chain()
    {
        InstanceId outer = InstanceId.Root.Child(NodePath.Of("整体", "组"), 1);
        InstanceId inner = outer.Child(NodePath.Of("整体", "组", "子"), 3);

        Assert.Equal(outer, inner.Parent);
        Assert.Equal("整体/组/子", inner.ContainerPath?.Value);
        Assert.Equal(3, inner.Sequence);
        Assert.Equal("root/整体/组#1/整体/组/子#3", inner.Text);
    }

    [Fact(DisplayName = "实例序号必须为正")]
    public void Sequence_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => InstanceId.Root.Child(NodePath.Of("整体"), 0));
    }
}