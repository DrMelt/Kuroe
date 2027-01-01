using Kuroe.Host.Ability.Gitea.Configuration;
using Xunit;

namespace Kuroe.Host.Ability.Gitea.Tests;

/// <summary>Gitea 仓库路径的解析与校验。</summary>
public sealed class GiteaRepositoryTests
{
    [Fact(DisplayName = "owner/name 可解析并保留大小写")]
    public void ParsesOwnerAndName()
    {
        Assert.True(GiteaRepository.TryParse("Acme/Hello-World.Tests", out GiteaRepository? parsed));
        GiteaRepository repository = Assert.IsType<GiteaRepository>(parsed);
        Assert.Equal("Acme", repository.Owner);
        Assert.Equal("Hello-World.Tests", repository.Name);
        Assert.Equal("Acme/Hello-World.Tests", repository.FullName);
    }

    [Theory(DisplayName = "非法仓库路径被拒绝")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("project")]
    [InlineData("group/")]
    [InlineData("/project")]
    [InlineData("group/pro ject")]
    [InlineData("group/sub/project")]
    [InlineData("group//project")]
    [InlineData("group/.")]
    [InlineData("../project")]
    [InlineData("group/..")]
    public void RejectsInvalidPaths(string? text)
    {
        Assert.False(GiteaRepository.TryParse(text, out _));
    }
}
