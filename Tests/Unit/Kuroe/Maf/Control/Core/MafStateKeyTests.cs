using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Maf.Control.Tests;

/// <summary>类型化状态键：作用域、名称与绑定编码。</summary>
public sealed class MafStateKeyTests
{
    [Fact(DisplayName = "状态键按作用域与名称编码")]
    public void State_keys_encode_scope_and_name()
    {
        MafNodeId node = new("node");
        MafStateKey meta = MafStateKey.Meta(node, MafStateName.Count);
        Assert.Equal("maf:node:meta", meta.ScopeText);
        Assert.Equal("count", meta.NameText);

        MafInstanceId instance = MafInstanceId.Root.Child(
            new MafNodeId("container"),
            new PublicationRevision(2));
        MafBindingKey binding = new(
            new PortName("input"),
            new MafNodeId("source"),
            new PortName("output"));
        MafStateKey key = MafStateKey.Instance(node, instance, MafStateName.Text(binding));

        Assert.Equal("maf:node:instance:root/container#2", key.ScopeText);
        Assert.Equal("text:input|source|output", key.NameText);
        Assert.Equal("rev:source", MafStateName.SourceRevision(new MafNodeId("source")).Encode());
        Assert.Equal(
            "container-output-revision:container",
            MafStateName.ContainerOutputRevision(new MafNodeId("container")).Encode());
    }

    [Fact(DisplayName = "状态键区分包含分隔符的不同绑定")]
    public void State_keys_do_not_collide_on_separators()
    {
        Assert.NotEqual(
            new MafBindingKey(new PortName("a|b"), new MafNodeId("c"), null).Encode(),
            new MafBindingKey(new PortName("a"), new MafNodeId("b|c"), null).Encode());
    }
}