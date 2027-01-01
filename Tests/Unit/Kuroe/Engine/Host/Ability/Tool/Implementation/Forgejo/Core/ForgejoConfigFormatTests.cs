using Kuroe.Host.Ability.Forgejo;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Tool.Implementation.Forgejo.Tests;

/// <summary>Forgejo 配置格式解释与注册。</summary>
public sealed class ForgejoConfigFormatTests
{
    private static readonly string Workspace = FixedTestRoot.Of("forgejo-config-format-tests");

    [Fact(DisplayName = "配置格式标识为 forgejo.json")]
    public void IdIsForgejoJson()
    {
        Assert.Equal("forgejo.json", new ForgejoConfigFormat().Id);
    }

    [Fact(DisplayName = "合法配置产出 Forgejo 配置段且不产出配置工具")]
    public void ValidConfigProducesSectionWithoutTools()
    {
        ToolConfigContent content = new ForgejoConfigFormat()
            .Read(
                new ToolConfigDocument(
                    "forgejo.json",
                    "forgejo.json",
                    """{"TokenEnvironment":"KUROE_FORGEJO_ACCESS_TOKEN","ApiBaseAddress":"https://codeberg.org/api/v1/"}"""),
                new ToolConfigContext(Workspace))
            .ThrowIfError();

        Assert.Empty(content.Tools);
        ForgejoConfigSection section = Assert.IsType<ForgejoConfigSection>(Assert.Single(content.Sections));
        Assert.Equal("KUROE_FORGEJO_ACCESS_TOKEN", section.App.TokenEnvironment);
    }

    [Fact(DisplayName = "非法配置按配置错误返回")]
    public void InvalidConfigReturnsError()
    {
        var result = new ForgejoConfigFormat().Read(
            new ToolConfigDocument("forgejo.json", "forgejo.json", "{}"),
            new ToolConfigContext(Workspace));

        result.AssertErrorsContainCode(ForgejoErrorCodes.Config);
    }

    [Fact(DisplayName = "注册后按标识找到格式")]
    public void RegisterAddsFormat()
    {
        ToolConfigFormats formats = new();

        ForgejoToolConfigs.RegisterInto(formats);

        Assert.NotNull(formats.Find("forgejo.json"));
    }
}
