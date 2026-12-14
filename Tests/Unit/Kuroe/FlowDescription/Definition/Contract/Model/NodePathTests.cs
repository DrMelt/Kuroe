using Kuroe.FlowDescription.Definition.Contract.Model;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Model;

/// <summary>节点路径值对象：段序列相等即相等。</summary>
public sealed class NodePathTests
{
    [Fact(DisplayName = "相同路径段与集合实例无关而相等")]
    public void PathsWithSameSegmentsAreEqualRegardlessOfCollectionInstance()
    {
        NodePath first = new([new NodeLabel("整体"), new NodeLabel("文档组"), new NodeLabel("撰写")]);
        NodePath second = new([new NodeLabel("整体"), new NodeLabel("文档组"), new NodeLabel("撰写")]);

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact(DisplayName = "不同路径段不相等")]
    public void PathsWithDifferentSegmentsAreNotEqual()
    {
        NodePath shallow = new([new NodeLabel("整体")]);
        NodePath deep = new([new NodeLabel("整体"), new NodeLabel("文档组")]);

        Assert.NotEqual(shallow, deep);
    }

    [Fact(DisplayName = "层级保持树顺序并由值拼接")]
    public void LevelsKeepTreeOrderAndValueJoinsThem()
    {
        NodePath path = new([new NodeLabel("整体"), new NodeLabel("文档组"), new NodeLabel("撰写")]);

        Assert.Equal(["整体", "文档组", "撰写"], path.Levels.Select(level => level.Value));
        Assert.Equal("整体/文档组/撰写", path.Value);
        Assert.Equal("整体/文档组/撰写", path.ToString());
    }

    [Fact(DisplayName = "位于判定比较容器路径段")]
    public void IsUnderComparesContainerSegments()
    {
        NodePath member = new([new NodeLabel("整体"), new NodeLabel("一"), new NodeLabel("实施")]);

        Assert.True(member.IsUnder(new NodePath([new NodeLabel("整体"), new NodeLabel("一")])));
        Assert.False(member.IsUnder(new NodePath([new NodeLabel("整体"), new NodeLabel("二")])));
    }
}
