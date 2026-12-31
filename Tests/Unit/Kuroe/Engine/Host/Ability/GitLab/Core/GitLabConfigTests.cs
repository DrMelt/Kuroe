using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitLab.Tests;

/// <summary>GitLab 配置解析与校验。</summary>
public sealed class GitLabConfigTests
{
    [Fact(DisplayName = "合法配置读出令牌变量与基础地址")]
    public void ValidConfigReadsAllFields()
    {
        GitLabAppConfig config = GitLabConfigs.Parse(
            """
            {
              "TokenEnvironment": "KUROE_GITLAB_ACCESS_TOKEN",
              "ApiBaseAddress": "https://gitlab.example.invalid/api/v4/"
            }
            """,
            "gitlab.json").ThrowIfError();

        Assert.Equal("KUROE_GITLAB_ACCESS_TOKEN", config.TokenEnvironment);
        Assert.Equal(new Uri("https://gitlab.example.invalid/api/v4/"), config.BaseAddress);
    }

    [Fact(DisplayName = "缺少令牌变量时报配置错误")]
    public void MissingTokenEnvironmentIsRejected()
    {
        var result = GitLabConfigs.Parse("{}", "gitlab.json");

        result.AssertErrorsContainCode(GitLabErrorCodes.Config);
        Assert.Contains("TokenEnvironment", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非法基础地址被拒绝")]
    public void InvalidBaseAddressIsRejected()
    {
        var result = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"ftp://example.invalid"}""",
            "gitlab.json");

        result.AssertErrorsContainCode(GitLabErrorCodes.Config);
    }

    [Fact(DisplayName = "非 JSON 配置按配置错误报出")]
    public void MalformedJsonIsConfigError()
    {
        var result = GitLabConfigs.Parse("{", "gitlab.json");

        result.AssertErrorsContainCode(GitLabErrorCodes.Config);
    }
}
