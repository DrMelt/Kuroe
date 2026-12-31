using Kuroe.Host.Ability.GitHub;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Tool.Implementation.GitHub.Tests;

/// <summary>GitHub 配置格式解释与注册。</summary>
public sealed class GitHubConfigFormatTests
{
    [Fact(DisplayName = "配置格式标识为 github.json")]
    public void IdIsGitHubJson()
    {
        Assert.Equal("github.json", new GitHubConfigFormat().Id);
    }

    [Fact(DisplayName = "合法配置产出 GitHub 配置段且不产出配置工具")]
    public void ValidConfigProducesSectionWithoutTools()
    {
        ToolConfigContent content = new GitHubConfigFormat()
            .Read(
                new ToolConfigDocument(
                    "github.json",
                    "github.json",
                    """{"AppId":"1","PrivateKeyEnvironment":"KEY"}"""),
                new ToolConfigContext(FixedTestRoot.Of("github-config-format-tests")))
            .ThrowIfError();

        Assert.Empty(content.Tools);
        GitHubConfigSection section = Assert.IsType<GitHubConfigSection>(Assert.Single(content.Sections));
        Assert.Equal("1", section.App.AppId);
    }

    [Fact(DisplayName = "非法配置按配置错误返回")]
    public void InvalidConfigReturnsError()
    {
        var result = new GitHubConfigFormat().Read(
            new ToolConfigDocument("github.json", "github.json", "{}"),
            new ToolConfigContext(FixedTestRoot.Of("github-config-format-tests")));

        result.AssertErrorsContainCode(GitHubErrorCodes.Config);
    }

    [Fact(DisplayName = "注册后按标识找到格式")]
    public void RegisterAddsFormat()
    {
        ToolConfigFormats formats = new();

        GitHubToolConfigs.RegisterInto(formats);

        Assert.NotNull(formats.Find("github.json"));
    }
}
