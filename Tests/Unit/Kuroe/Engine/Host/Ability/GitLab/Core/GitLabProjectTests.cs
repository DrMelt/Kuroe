using Kuroe.Host.Ability.GitLab.Configuration;
using Xunit;

namespace Kuroe.Host.Ability.GitLab.Tests;

/// <summary>GitLab 项目路径的解析与校验。</summary>
public sealed class GitLabProjectTests
{
    [Fact(DisplayName = "单级与多级命名空间可解析并保留大小写")]
    public void ParsesNamespaceAndProject()
    {
        Assert.True(GitLabProject.TryParse("group/sub/Hello-World.Tests", out GitLabProject? parsed));
        GitLabProject project = Assert.IsType<GitLabProject>(parsed);
        Assert.Equal("group/sub", project.Namespace);
        Assert.Equal("Hello-World.Tests", project.Name);
        Assert.Equal("group/sub/Hello-World.Tests", project.FullPath);
    }

    [Fact(DisplayName = "按命名空间与项目名建立项目并拒绝非法段")]
    public void CreatesProjectFromNamespaceAndName()
    {
        Assert.True(GitLabProject.TryCreate("group/sub", "Hello-World.Tests", out GitLabProject? parsed));
        GitLabProject project = Assert.IsType<GitLabProject>(parsed);
        Assert.Equal("group/sub", project.Namespace);
        Assert.Equal("Hello-World.Tests", project.Name);
        Assert.Equal("group/sub/Hello-World.Tests", project.FullPath);

        Assert.False(GitLabProject.TryCreate("group", "sub/project", out _));
        Assert.False(GitLabProject.TryCreate("group//sub", "project", out _));
        Assert.False(GitLabProject.TryCreate("", "project", out _));
        Assert.False(GitLabProject.TryCreate(null, "project", out _));
        Assert.False(GitLabProject.TryCreate("group", null, out _));
    }

    [Theory(DisplayName = "非法项目路径被拒绝")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("project")]
    [InlineData("group/")]
    [InlineData("/project")]
    [InlineData("group/pro ject")]
    [InlineData("group//project")]
    [InlineData("group/.")]
    [InlineData("../project")]
    [InlineData("group/..")]
    public void RejectsInvalidPaths(string? text)
    {
        Assert.False(GitLabProject.TryParse(text, out _));
    }
}
