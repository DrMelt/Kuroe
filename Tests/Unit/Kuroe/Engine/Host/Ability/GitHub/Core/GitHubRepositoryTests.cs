using Kuroe.Host.Ability.GitHub.Configuration;
using Xunit;

namespace Kuroe.Host.Ability.GitHub.Tests;

/// <summary>GitHub 仓库名的解析与校验。</summary>
public sealed class GitHubRepositoryTests
{
    [Fact(DisplayName = "owner/name 形式可解析并保留大小写")]
    public void ParsesOwnerAndName()
    {
        Assert.True(GitHubRepository.TryParse("OctoCat/Hello-World.Tests", out GitHubRepository? parsed));
        GitHubRepository repository = Assert.IsType<GitHubRepository>(parsed);
        Assert.Equal("OctoCat", repository.Owner);
        Assert.Equal("Hello-World.Tests", repository.Name);
        Assert.Equal("OctoCat/Hello-World.Tests", repository.FullName);
    }

    [Theory(DisplayName = "非法仓库名被拒绝")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("owner")]
    [InlineData("owner/")]
    [InlineData("/name")]
    [InlineData("owner/name/extra")]
    [InlineData("own er/name")]
    [InlineData("./name")]
    [InlineData("owner/..")]
    [InlineData("../name")]
    public void RejectsInvalidNames(string? text)
    {
        Assert.False(GitHubRepository.TryParse(text, out _));
    }
}
