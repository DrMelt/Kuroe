using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitHub.Tests;

/// <summary>GitHub App 配置解析与校验。</summary>
public sealed class GitHubConfigTests
{
    [Fact(DisplayName = "合法配置读出 AppId、私钥变量、安装标识与基础地址")]
    public void ValidConfigReadsAllFields()
    {
        GitHubAppConfig config = GitHubConfigs.Parse(
            """
            {
              "AppId": "12345",
              "PrivateKeyEnvironment": "KUROE_GITHUB_APP_PRIVATE_KEY",
              "InstallationId": 77,
              "ApiBaseAddress": "https://github.example.invalid/"
            }
            """,
            "github.json").ThrowIfError();

        Assert.Equal("12345", config.AppId);
        Assert.Equal("KUROE_GITHUB_APP_PRIVATE_KEY", config.PrivateKeyEnvironment);
        Assert.Equal(77, config.InstallationId);
        Assert.Equal(new Uri("https://github.example.invalid/"), config.BaseAddress);
    }

    [Fact(DisplayName = "缺少 AppId 与私钥变量时一次给出全部错误")]
    public void MissingRequiredFieldsReportAllErrors()
    {
        var result = GitHubConfigs.Parse("{}", "github.json");

        result.AssertErrorsContainCode(GitHubErrorCodes.Config);
        Assert.Contains("AppId", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
        Assert.Contains("PrivateKeyEnvironment", result.ErrorsOrEmptyList[1].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非正安装标识与非法基础地址被拒绝")]
    public void InvalidValuesAreRejected()
    {
        var result = GitHubConfigs.Parse(
            """
            {
              "AppId": "1",
              "PrivateKeyEnvironment": "KEY",
              "InstallationId": 0,
              "ApiBaseAddress": "ftp://example.invalid"
            }
            """,
            "github.json");

        result.AssertErrorsContainCode(GitHubErrorCodes.Config);
        Assert.Contains(result.ErrorsOrEmptyList, error => error.Description.Contains("InstallationId", StringComparison.Ordinal));
        Assert.Contains(result.ErrorsOrEmptyList, error => error.Description.Contains("ApiBaseAddress", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "非 JSON 配置按配置错误报出")]
    public void MalformedJsonIsConfigError()
    {
        var result = GitHubConfigs.Parse("{", "github.json");

        result.AssertErrorsContainCode(GitHubErrorCodes.Config);
    }
}
