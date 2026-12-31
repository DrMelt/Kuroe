using Kuroe.Host.Ability.GitLab;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Tool.Implementation.GitLab.Tests;

/// <summary>GitLab 配置格式解释与注册。</summary>
public sealed class GitLabConfigFormatTests
{
    private static readonly string Workspace = FixedTestRoot.Of("gitlab-config-format-tests");

    [Fact(DisplayName = "配置格式标识为 gitlab.json")]
    public void IdIsGitLabJson()
    {
        Assert.Equal("gitlab.json", new GitLabConfigFormat().Id);
    }

    [Fact(DisplayName = "合法配置产出 GitLab 配置段且不产出配置工具")]
    public void ValidConfigProducesSectionWithoutTools()
    {
        ToolConfigContent content = new GitLabConfigFormat()
            .Read(
                new ToolConfigDocument(
                    "gitlab.json",
                    "gitlab.json",
                    """{"TokenEnvironment":"KUROE_GITLAB_ACCESS_TOKEN"}"""),
                new ToolConfigContext(Workspace))
            .ThrowIfError();

        Assert.Empty(content.Tools);
        GitLabConfigSection section = Assert.IsType<GitLabConfigSection>(Assert.Single(content.Sections));
        Assert.Equal("KUROE_GITLAB_ACCESS_TOKEN", section.App.TokenEnvironment);
    }

    [Fact(DisplayName = "非法配置按配置错误返回")]
    public void InvalidConfigReturnsError()
    {
        var result = new GitLabConfigFormat().Read(
            new ToolConfigDocument("gitlab.json", "gitlab.json", "{}"),
            new ToolConfigContext(Workspace));

        result.AssertErrorsContainCode(GitLabErrorCodes.Config);
    }

    [Fact(DisplayName = "注册后按标识找到格式")]
    public void RegisterAddsFormat()
    {
        ToolConfigFormats formats = new();

        GitLabToolConfigs.RegisterInto(formats);

        Assert.NotNull(formats.Find("gitlab.json"));
    }
}
