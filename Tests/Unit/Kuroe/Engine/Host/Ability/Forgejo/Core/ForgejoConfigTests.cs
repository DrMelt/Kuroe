using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Forgejo.Tests;

/// <summary>Forgejo 配置解析与校验。</summary>
public sealed class ForgejoConfigTests
{
    [Fact(DisplayName = "合法配置读出令牌变量与基础地址")]
    public void ValidConfigReadsAllFields()
    {
        ForgejoAppConfig config = ForgejoConfigs.Parse(
            """
            {
              "TokenEnvironment": "KUROE_FORGEJO_ACCESS_TOKEN",
              "ApiBaseAddress": "https://codeberg.org/api/v1/"
            }
            """,
            "forgejo.json").ThrowIfError();

        Assert.Equal("KUROE_FORGEJO_ACCESS_TOKEN", config.TokenEnvironment);
        Assert.Equal(new Uri("https://codeberg.org/api/v1/"), config.BaseAddress);
    }

    [Fact(DisplayName = "缺少令牌变量时报配置错误")]
    public void MissingTokenEnvironmentIsRejected()
    {
        var result = ForgejoConfigs.Parse(
            """{"ApiBaseAddress":"https://codeberg.org/api/v1/"}""",
            "forgejo.json");

        result.AssertErrorsContainCode(ForgejoErrorCodes.Config);
        Assert.Contains("TokenEnvironment", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "缺少基础地址时报配置错误")]
    public void MissingBaseAddressIsRejected()
    {
        var result = ForgejoConfigs.Parse(
            """{"TokenEnvironment":"KEY"}""",
            "forgejo.json");

        result.AssertErrorsContainCode(ForgejoErrorCodes.Config);
        Assert.Contains("ApiBaseAddress", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非法基础地址被拒绝")]
    public void InvalidBaseAddressIsRejected()
    {
        var result = ForgejoConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"ftp://example.invalid"}""",
            "forgejo.json");

        result.AssertErrorsContainCode(ForgejoErrorCodes.Config);
    }

    [Fact(DisplayName = "非 JSON 配置按配置错误报出")]
    public void MalformedJsonIsConfigError()
    {
        var result = ForgejoConfigs.Parse("{", "forgejo.json");

        result.AssertErrorsContainCode(ForgejoErrorCodes.Config);
    }
}
