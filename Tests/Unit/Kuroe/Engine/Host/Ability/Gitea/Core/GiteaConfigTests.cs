using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Gitea.Tests;

/// <summary>Gitea 配置解析与校验。</summary>
public sealed class GiteaConfigTests
{
    [Fact(DisplayName = "合法配置读出令牌变量与基础地址")]
    public void ValidConfigReadsAllFields()
    {
        GiteaAppConfig config = GiteaConfigs.Parse(
            """
            {
              "TokenEnvironment": "KUROE_GITEA_ACCESS_TOKEN",
              "ApiBaseAddress": "https://gitea.example.invalid/api/v1/"
            }
            """,
            "gitea.json").ThrowIfError();

        Assert.Equal("KUROE_GITEA_ACCESS_TOKEN", config.TokenEnvironment);
        Assert.Equal(new Uri("https://gitea.example.invalid/api/v1/"), config.BaseAddress);
    }

    [Fact(DisplayName = "缺少令牌变量时报配置错误")]
    public void MissingTokenEnvironmentIsRejected()
    {
        var result = GiteaConfigs.Parse(
            """{"ApiBaseAddress":"https://gitea.example.invalid/api/v1/"}""",
            "gitea.json");

        result.AssertErrorsContainCode(GiteaErrorCodes.Config);
        Assert.Contains("TokenEnvironment", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "缺少基础地址时报配置错误")]
    public void MissingBaseAddressIsRejected()
    {
        var result = GiteaConfigs.Parse(
            """{"TokenEnvironment":"KEY"}""",
            "gitea.json");

        result.AssertErrorsContainCode(GiteaErrorCodes.Config);
        Assert.Contains("ApiBaseAddress", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非法基础地址被拒绝")]
    public void InvalidBaseAddressIsRejected()
    {
        var result = GiteaConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"ftp://example.invalid"}""",
            "gitea.json");

        result.AssertErrorsContainCode(GiteaErrorCodes.Config);
    }

    [Fact(DisplayName = "非 JSON 配置按配置错误报出")]
    public void MalformedJsonIsConfigError()
    {
        var result = GiteaConfigs.Parse("{", "gitea.json");

        result.AssertErrorsContainCode(GiteaErrorCodes.Config);
    }
}
