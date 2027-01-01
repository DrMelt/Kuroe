using Kuroe.Host.Ability.Gitea;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Tool.Implementation.Gitea.Tests;

/// <summary>Gitea 配置格式解释与注册。</summary>
public sealed class GiteaConfigFormatTests
{
    private static readonly string Workspace = FixedTestRoot.Of("gitea-config-format-tests");

    [Fact(DisplayName = "配置格式标识为 gitea.json")]
    public void IdIsGiteaJson()
    {
        Assert.Equal("gitea.json", new GiteaConfigFormat().Id);
    }

    [Fact(DisplayName = "合法配置产出 Gitea 配置段且不产出配置工具")]
    public void ValidConfigProducesSectionWithoutTools()
    {
        ToolConfigContent content = new GiteaConfigFormat()
            .Read(
                new ToolConfigDocument(
                    "gitea.json",
                    "gitea.json",
                    """{"TokenEnvironment":"KUROE_GITEA_ACCESS_TOKEN","ApiBaseAddress":"https://gitea.example.invalid/api/v1/"}"""),
                new ToolConfigContext(Workspace))
            .ThrowIfError();

        Assert.Empty(content.Tools);
        GiteaConfigSection section = Assert.IsType<GiteaConfigSection>(Assert.Single(content.Sections));
        Assert.Equal("KUROE_GITEA_ACCESS_TOKEN", section.App.TokenEnvironment);
    }

    [Fact(DisplayName = "非法配置按配置错误返回")]
    public void InvalidConfigReturnsError()
    {
        var result = new GiteaConfigFormat().Read(
            new ToolConfigDocument("gitea.json", "gitea.json", "{}"),
            new ToolConfigContext(Workspace));

        result.AssertErrorsContainCode(GiteaErrorCodes.Config);
    }

    [Fact(DisplayName = "注册后按标识找到格式")]
    public void RegisterAddsFormat()
    {
        ToolConfigFormats formats = new();

        GiteaToolConfigs.RegisterInto(formats);

        Assert.NotNull(formats.Find("gitea.json"));
    }
}
