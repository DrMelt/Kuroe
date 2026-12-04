using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>缩进文本转标准树：两级空格一层，行文本去掉缩进后进入节点，空行不进入树。</summary>
public sealed class PageTreesTests
{
    [Fact(DisplayName = "按缩进把文本行转为父子节点")]
    public void Lines_become_nested_nodes()
    {
        IReadOnlyList<ContentLine> lines =
        [
            new("工具", Tone.Section),
            new("  文件", Tone.Section),
            new("    读取", Tone.Normal),
            new("  命令", Tone.Section),
        ];

        PageTree tree = PageTrees.FromLines(lines);

        PageTreeNode root = Assert.Single(tree.Roots);
        Assert.Equal("工具", root.Text);
        Assert.Equal(["文件", "命令"], root.Children.Select(child => child.Text));
        Assert.Equal("读取", Assert.Single(root.Children[0].Children).Text);
    }

    [Fact(DisplayName = "空行不进入树，首行作为根")]
    public void Blank_lines_are_skipped()
    {
        PageTree tree = PageTrees.FromLines([
            new ContentLine("", Tone.Normal),
            new("根", Tone.Normal),
        ]);

        Assert.Equal("根", Assert.Single(tree.Roots).Text);
    }
}