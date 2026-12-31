using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitLab.Tests;

/// <summary>GitLab 权限声明与操作权限要求。</summary>
public sealed class GitLabPermissionsTests
{
    [Fact(DisplayName = "未声明权限时允许全部操作")]
    public void NoDeclaredPermissionsAllowsAllOperations()
    {
        GitLabAppConfig config = new("KEY");

        Assert.All(Enum.GetValues<GitLabOperation>(), operation => Assert.True(config.Allows(operation)));
        Assert.Equal(7, GitLabPermissions.AllowedOperations(config.GrantedPermissions).Count);
    }

    [Fact(DisplayName = "只读权限不含写操作")]
    public void ReadPermissionsExcludeWriteOperations()
    {
        GitLabAppConfig config = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"read_api":"read"}}""",
            "gitlab.json").ThrowIfError();

        Assert.True(config.Allows(GitLabOperation.GetProject));
        Assert.True(config.Allows(GitLabOperation.ListIssues));
        Assert.True(config.Allows(GitLabOperation.GetIssue));
        Assert.True(config.Allows(GitLabOperation.GetMergeRequest));
        Assert.False(config.Allows(GitLabOperation.CreateIssue));
        Assert.False(config.Allows(GitLabOperation.CreateIssueNote));
        Assert.False(config.Allows(GitLabOperation.CreateMergeRequest));
    }

    [Fact(DisplayName = "api 写权限放行全部写操作")]
    public void WritePermissionsCoverWriteOperations()
    {
        GitLabAppConfig config = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"api":"write"}}""",
            "gitlab.json").ThrowIfError();

        Assert.True(config.Allows(GitLabOperation.CreateIssue));
        Assert.True(config.Allows(GitLabOperation.CreateIssueNote));
        Assert.True(config.Allows(GitLabOperation.CreateMergeRequest));
        Assert.False(config.Allows(GitLabOperation.GetProject));
    }

    [Fact(DisplayName = "api 只接受 write，声明 read 被拒绝")]
    public void ApiWriteOnlyPermissionRejectsRead()
    {
        var result = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"api":"read"}}""",
            "gitlab.json");

        result.AssertErrorsContainCode(GitLabErrorCodes.Config);
    }

    [Fact(DisplayName = "未知权限名、非法级别与 null 值被拒绝")]
    public void InvalidPermissionsAreRejected()
    {
        var badName = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"repository":"read"}}""",
            "gitlab.json");
        var badLevel = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"read_api":"admin"}}""",
            "gitlab.json");
        var numeric = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"read_api":"2"}}""",
            "gitlab.json");
        var nul = GitLabConfigs.Parse(
            """{"TokenEnvironment":"KEY","Permissions":{"read_api":null}}""",
            "gitlab.json");

        badName.AssertErrorsContainCode(GitLabErrorCodes.Config);
        badLevel.AssertErrorsContainCode(GitLabErrorCodes.Config);
        numeric.AssertErrorsContainCode(GitLabErrorCodes.Config);
        nul.AssertErrorsContainCode(GitLabErrorCodes.Config);
    }
}
