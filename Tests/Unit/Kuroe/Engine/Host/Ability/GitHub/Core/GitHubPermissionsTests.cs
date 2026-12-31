using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitHub.Tests;

/// <summary>GitHub App 权限声明与操作权限要求。</summary>
public sealed class GitHubPermissionsTests
{
    [Fact(DisplayName = "未声明权限时允许全部操作")]
    public void NoDeclaredPermissionsAllowsAllOperations()
    {
        GitHubAppConfig config = new("1", "KEY");

        Assert.All(Enum.GetValues<GitHubOperation>(), operation => Assert.True(config.Allows(operation)));
        Assert.Equal(6, GitHubPermissions.AllowedOperations(config.GrantedPermissions).Count);
    }

    [Fact(DisplayName = "按权限过滤操作，只读权限不含写操作")]
    public void ReadPermissionsExcludeWriteOperations()
    {
        GitHubAppConfig config = GitHubConfigs.Parse(
            """
            {
              "AppId": "1",
              "PrivateKeyEnvironment": "KEY",
              "Permissions": {
                "contents": "read",
                "issues": "read",
                "pull_requests": "read"
              }
            }
            """,
            "github.json").ThrowIfError();

        Assert.True(config.Allows(GitHubOperation.GetRepository));
        Assert.True(config.Allows(GitHubOperation.ListIssues));
        Assert.True(config.Allows(GitHubOperation.GetPullRequest));
        Assert.False(config.Allows(GitHubOperation.CreateIssue));
        Assert.False(config.Allows(GitHubOperation.CreateIssueComment));
        Assert.False(config.Allows(GitHubOperation.CreateCheckRun));
    }

    [Fact(DisplayName = "issues 写权限覆盖 Issue 与评论，checks 写权限覆盖 Check Run")]
    public void WritePermissionsCoverSpecificOperations()
    {
        GitHubAppConfig config = GitHubConfigs.Parse(
            """
            {
              "AppId": "1",
              "PrivateKeyEnvironment": "KEY",
              "Permissions": {
                "issues": "write",
                "checks": "write"
              }
            }
            """,
            "github.json").ThrowIfError();

        Assert.True(config.Allows(GitHubOperation.CreateIssue));
        Assert.True(config.Allows(GitHubOperation.CreateIssueComment));
        Assert.True(config.Allows(GitHubOperation.CreateCheckRun));
        Assert.False(config.Allows(GitHubOperation.GetRepository));
    }

    [Fact(DisplayName = "未知权限名与非法级别被拒绝")]
    public void InvalidPermissionsAreRejected()
    {
        var badName = GitHubConfigs.Parse(
            """{"AppId":"1","PrivateKeyEnvironment":"KEY","Permissions":{"administration":"read"}}""",
            "github.json");
        var badLevel = GitHubConfigs.Parse(
            """{"AppId":"1","PrivateKeyEnvironment":"KEY","Permissions":{"issues":"admin"}}""",
            "github.json");

        badName.AssertErrorsContainCode(GitHubErrorCodes.Config);
        badLevel.AssertErrorsContainCode(GitHubErrorCodes.Config);
    }

    [Fact(DisplayName = "数字与非 read/write 级别按配置错误拒绝")]
    public void NumericPermissionLevelIsRejected()
    {
        var numeric = GitHubConfigs.Parse(
            """{"AppId":"1","PrivateKeyEnvironment":"KEY","Permissions":{"issues":"2"}}""",
            "github.json");

        numeric.AssertErrorsContainCode(GitHubErrorCodes.Config);
    }

    [Fact(DisplayName = "权限值为 null 时按配置错误报出")]
    public void NullPermissionValueIsRejected()
    {
        var nul = GitHubConfigs.Parse(
            """{"AppId":"1","PrivateKeyEnvironment":"KEY","Permissions":{"issues":null}}""",
            "github.json");

        nul.AssertErrorsContainCode(GitHubErrorCodes.Config);
    }
}
