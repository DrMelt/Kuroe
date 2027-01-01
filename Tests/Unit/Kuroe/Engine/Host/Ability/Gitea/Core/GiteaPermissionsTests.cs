using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Gitea.Tests;

/// <summary>Gitea 权限声明与操作权限要求。</summary>
public sealed class GiteaPermissionsTests
{
    [Fact(DisplayName = "未声明权限时允许全部操作")]
    public void NoDeclaredPermissionsAllowsAllOperations()
    {
        GiteaAppConfig config = new("KEY", new Uri("https://gitea.example.invalid/api/v1/"));

        Assert.All(Enum.GetValues<GiteaOperation>(), operation => Assert.True(config.Allows(operation)));
        Assert.Equal(8, GiteaPermissions.AllowedOperations(config.GrantedPermissions).Count);
    }

    [Fact(DisplayName = "只读权限不含写操作")]
    public void ReadPermissionsExcludeWriteOperations()
    {
        GiteaAppConfig config = GiteaConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://gitea.example.invalid/api/v1/","Permissions":{"issue":"read","repository":"read"}}""",
            "gitea.json").ThrowIfError();

        Assert.True(config.Allows(GiteaOperation.GetRepository));
        Assert.True(config.Allows(GiteaOperation.ListIssues));
        Assert.True(config.Allows(GiteaOperation.GetIssue));
        Assert.True(config.Allows(GiteaOperation.GetPullRequest));
        Assert.False(config.Allows(GiteaOperation.CreateIssue));
        Assert.False(config.Allows(GiteaOperation.CreateIssueComment));
        Assert.False(config.Allows(GiteaOperation.CreatePullRequest));
        Assert.False(config.Allows(GiteaOperation.CreateCommitStatus));
    }

    [Fact(DisplayName = "写权限放行对应写操作并包含读")]
    public void WritePermissionsCoverWriteOperations()
    {
        GiteaAppConfig config = GiteaConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://gitea.example.invalid/api/v1/","Permissions":{"issue":"write","repository":"write"}}""",
            "gitea.json").ThrowIfError();

        Assert.True(config.Allows(GiteaOperation.CreateIssue));
        Assert.True(config.Allows(GiteaOperation.CreateIssueComment));
        Assert.True(config.Allows(GiteaOperation.CreatePullRequest));
        Assert.True(config.Allows(GiteaOperation.CreateCommitStatus));
        Assert.True(config.Allows(GiteaOperation.GetRepository));
        Assert.True(config.Allows(GiteaOperation.ListIssues));
    }

    [Fact(DisplayName = "仓库写权限不能创建 Issue")]
    public void RepositoryWriteCannotCreateIssue()
    {
        GiteaAppConfig config = GiteaConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://gitea.example.invalid/api/v1/","Permissions":{"repository":"write"}}""",
            "gitea.json").ThrowIfError();

        Assert.True(config.Allows(GiteaOperation.CreatePullRequest));
        Assert.False(config.Allows(GiteaOperation.CreateIssue));
        Assert.False(config.Allows(GiteaOperation.ListIssues));
    }

    [Fact(DisplayName = "未知权限名、非法级别与 null 值被拒绝")]
    public void InvalidPermissionsAreRejected()
    {
        const string prefix = """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://gitea.example.invalid/api/v1/","Permissions":""";
        var badName = GiteaConfigs.Parse(prefix + """{"read_api":"read"}}""", "gitea.json");
        var badLevel = GiteaConfigs.Parse(prefix + """{"issue":"admin"}}""", "gitea.json");
        var numeric = GiteaConfigs.Parse(prefix + """{"issue":"2"}}""", "gitea.json");
        var nul = GiteaConfigs.Parse(prefix + """{"issue":null}}""", "gitea.json");

        badName.AssertErrorsContainCode(GiteaErrorCodes.Config);
        badLevel.AssertErrorsContainCode(GiteaErrorCodes.Config);
        numeric.AssertErrorsContainCode(GiteaErrorCodes.Config);
        nul.AssertErrorsContainCode(GiteaErrorCodes.Config);
    }
}
