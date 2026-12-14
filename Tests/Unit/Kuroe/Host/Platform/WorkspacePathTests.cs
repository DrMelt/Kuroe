using Xunit;

namespace Kuroe.Host.Platform.Tests;

/// <summary>工作区路径关系判断的纯函数行为。</summary>
public sealed class WorkspacePathTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "kuroe-workspace"));

    [Fact(DisplayName = "相同判定忽略末尾目录分隔符")]
    public void IsSameIgnoresTrailingDirectorySeparators()
    {
        Assert.True(WorkspacePath.IsSame(Root, Root + Path.DirectorySeparatorChar));
        Assert.True(WorkspacePath.IsSame(Root + Path.DirectorySeparatorChar, Root));
    }

    [Fact(DisplayName = "相同判定拒绝共有前缀的兄弟路径")]
    public void IsSameRejectsASiblingWithACommonPrefix()
    {
        Assert.False(WorkspacePath.IsSame(Root, Root + "2"));
    }

    [Fact(DisplayName = "相同判定按给定规则比较")]
    public void IsSameComparesWithTheGivenRule()
    {
        string upper = Root.ToUpperInvariant();

        Assert.True(WorkspacePath.IsSame(Root, upper, StringComparison.OrdinalIgnoreCase));
        Assert.False(WorkspacePath.IsSame(Root, upper, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "位于判定排除目录本身")]
    public void IsWithinExcludesTheDirectoryItself()
    {
        Assert.False(WorkspacePath.IsWithin(Root, Root));
        Assert.False(WorkspacePath.IsWithin(Root, Root + Path.DirectorySeparatorChar));
    }

    [Fact(DisplayName = "位于判定接受后代并忽略末尾分隔符")]
    public void IsWithinAcceptsADescendantAndIgnoresTrailingSeparators()
    {
        string child = Path.Combine(Root, "child");

        Assert.True(WorkspacePath.IsWithin(Root, child));
        Assert.True(WorkspacePath.IsWithin(Root + Path.DirectorySeparatorChar, child));
        Assert.False(WorkspacePath.IsWithin(Root, Root + "2"));
    }

    [Fact(DisplayName = "相对路径以基准目录为根")]
    public void RelativeUsesTheBaseDirectory()
    {
        Assert.Equal(".", WorkspacePath.Relative(Root, Root));
        Assert.Equal("child", WorkspacePath.Relative(Root, Path.Combine(Root, "child")));
    }

    [Fact(DisplayName = "相对路径拒绝基准目录之外的路径")]
    public void RelativeRejectsAPathOutsideTheBaseDirectory()
    {
        string outside = Path.Combine(Path.GetTempPath(), "kuroe-workspace-other");

        Assert.Throws<ArgumentException>(() => WorkspacePath.Relative(Root, outside));
    }
}