using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

using Xunit;

namespace Kuroe.Presentation.Tests.Presentation;

/// <summary>工具修改的勾选树：按路径分段成层，已有前缀合为分支，目录外的清单路径也保留为节点；
/// 初始勾选按前缀覆盖给出，确认后的文本按原顺序保留仍被选中的条目并把新路径接在末尾。</summary>
public sealed class ToolChoicesTests
{
    [Fact(DisplayName = "勾选树按工具目录建层，前缀条目合为分支，目录外的清单路径也保留")]
    public void TheTreeKeepsPrefixesAndUnknownEntries()
    {
        StubToolCatalog catalog = new(
            new ToolCatalogEntry("file/read/ReadFile", "ReadFile", "读取文件", "路径*", null),
            new ToolCatalogEntry("file/write/WriteFile", "WriteFile", "写入文件", "内容*", null),
            new ToolCatalogEntry("KuroeInfo/ListTasks", "ListTasks", "列出任务", string.Empty, null));

        CheckTree tree = ToolChoices.Build(catalog.All(), "file/read\nmcp/files");

        CheckNode file = tree.Roots[0];
        Assert.Equal(["file", "KuroeInfo", "mcp"], tree.Roots.Select(root => root.Path));
        Assert.Equal(["file", "KuroeInfo", "mcp"], tree.Roots.Select(root => root.Text));
        Assert.Equal(["read", "write"], file.Children.Select(child => child.Text));
        Assert.Contains("ReadFile", file.Children[0].Children[0].Text, StringComparison.Ordinal);
        Assert.Equal("mcp/files", tree.Roots[2].Children[0].Path);
        Assert.Equal("files", tree.Roots[2].Children[0].Text);
        Assert.True(tree.Roots[2].Children[0].Checked);
        Assert.True(file.Known);
        Assert.False(tree.Roots[2].Known);
    }

    [Fact(DisplayName = "可选路径前缀进入勾选树并标为目录内，当前清单里的未知条目不算目录内")]
    public void PrefixesJoinTheTreeAsKnownNodes()
    {
        StubToolCatalog catalog = new(
            new ToolCatalogEntry("file/read/ReadFile", "ReadFile", "读取文件", string.Empty, null));

        CheckTree tree = ToolChoices.Build(catalog.All(), "mcp/extra", ["mcp/files", "mcp/remote"]);

        CheckNode mcp = Assert.Single(tree.Roots, root => root.Path == "mcp");
        Assert.False(mcp.Known);
        Assert.Equal(["files", "remote", "extra"], mcp.Children.Select(child => child.Text));
        CheckNode files = Assert.Single(mcp.Children, child => child.Path == "mcp/files");
        CheckNode remote = Assert.Single(mcp.Children, child => child.Path == "mcp/remote");
        Assert.True(files.Known);
        Assert.True(remote.Known);
        Assert.False(Assert.Single(mcp.Children, child => child.Path == "mcp/extra").Known);
    }

    [Fact(DisplayName = "初始勾选按清单前缀覆盖给出")]
    public void InitialChecksFollowThePrefixSemantics()
    {
        StubToolCatalog catalog = new(
            new ToolCatalogEntry("file/read/ReadFile", "ReadFile", "读取文件", string.Empty, null),
            new ToolCatalogEntry("file/write/WriteFile", "WriteFile", "写入文件", string.Empty, null),
            new ToolCatalogEntry("GetLocalTime", "GetLocalTime", "查询时间", string.Empty, null));

        CheckTree tree = ToolChoices.Build(catalog.All(), "file/read\nGetLocalTime");

        CheckNode file = tree.Roots[0];
        Assert.False(file.Checked);
        CheckNode read = file.Children[0];
        Assert.True(read.Checked);
        Assert.True(read.Children[0].Checked);
        Assert.False(file.Children[1].Checked);
        CheckNode time = Assert.Single(tree.Roots, root => root.Path == "GetLocalTime");
        Assert.True(time.Checked);
    }

    [Fact(DisplayName = "确认文本保留当前条目的原顺序，新路径按选择顺序接在末尾")]
    public void FormattingKeepsCurrentOrderAndAppendsNewPaths()
    {
        string text = ToolChoices.Format(
            "GetLocalTime\nKuroeInfo, file/read\nmcp/files",
            ["GetLocalTime", "KuroeInfo", "file/read", "mcp/files", "file/write", "git/read"]);

        Assert.Equal("GetLocalTime\nKuroeInfo\nfile/read\nmcp/files\nfile/write\ngit/read", text);
        Assert.Equal(string.Empty, ToolChoices.Format("GetLocalTime", []));
    }

    [Fact(DisplayName = "确认文本对重复项去重")]
    public void FormattingDeduplicates()
    {
        Assert.Equal("file/read\nGetLocalTime", ToolChoices.Format("file/read", ["file/read", "GetLocalTime", "file/read"]));
    }
}
