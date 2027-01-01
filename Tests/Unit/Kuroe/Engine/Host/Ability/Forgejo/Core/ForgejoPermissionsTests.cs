using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Forgejo.Tests;

/// <summary>Forgejo 权限声明与操作权限要求。</summary>
public sealed class ForgejoPermissionsTests
{
    [Fact(DisplayName = "未声明权限时允许全部操作")]
    public void NoDeclaredPermissionsAllowsAllOperations()
    {
        ForgejoAppConfig config = new("KEY", new Uri("https://forgejo.example.invalid/api/v1/"));

        Assert.All(Enum.GetValues<ForgejoOperation>(), operation => Assert.True(config.Allows(operation)));
        Assert.Equal(8, ForgejoPermissions.AllowedOperations(config.GrantedPermissions).Count);
    }

    [Fact(DisplayName = "只读权限不含写操作")]
    public void ReadPermissionsExcludeWriteOperations()
    {
        ForgejoAppConfig config = ForgejoConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://forgejo.example.invalid/api/v1/","Permissions":{"issue":"read","repository":"read"}}""",
            "forgejo.json").ThrowIfError();

        Assert.True(config.Allows(ForgejoOperation.GetRepository));
        Assert.True(config.Allows(ForgejoOperation.ListIssues));
        Assert.True(config.Allows(ForgejoOperation.GetIssue));
        Assert.True(config.Allows(ForgejoOperation.GetPullRequest));
        Assert.False(config.Allows(ForgejoOperation.CreateIssue));
        Assert.False(config.Allows(ForgejoOperation.CreateIssueComment));
        Assert.False(config.Allows(ForgejoOperation.CreatePullRequest));
        Assert.False(config.Allows(ForgejoOperation.CreateCommitStatus));
    }

    [Fact(DisplayName = "写权限放行对应写操作并包含读")]
    public void WritePermissionsCoverWriteOperations()
    {
        ForgejoAppConfig config = ForgejoConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://forgejo.example.invalid/api/v1/","Permissions":{"issue":"write","repository":"write"}}""",
            "forgejo.json").ThrowIfError();

        Assert.True(config.Allows(ForgejoOperation.CreateIssue));
        Assert.True(config.Allows(ForgejoOperation.CreateIssueComment));
        Assert.True(config.Allows(ForgejoOperation.CreatePullRequest));
        Assert.True(config.Allows(ForgejoOperation.CreateCommitStatus));
        Assert.True(config.Allows(ForgejoOperation.GetRepository));
        Assert.True(config.Allows(ForgejoOperation.ListIssues));
    }

    [Fact(DisplayName = "仓库写权限不能创建 Issue")]
    public void RepositoryWriteCannotCreateIssue()
    {
        ForgejoAppConfig config = ForgejoConfigs.Parse(
            """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://forgejo.example.invalid/api/v1/","Permissions":{"repository":"write"}}""",
            "forgejo.json").ThrowIfError();

        Assert.True(config.Allows(ForgejoOperation.CreatePullRequest));
        Assert.False(config.Allows(ForgejoOperation.CreateIssue));
        Assert.False(config.Allows(ForgejoOperation.ListIssues));
    }

    [Fact(DisplayName = "未知权限名、非法级别与 null 值被拒绝")]
    public void InvalidPermissionsAreRejected()
    {
        const string prefix = """{"TokenEnvironment":"KEY","ApiBaseAddress":"https://forgejo.example.invalid/api/v1/","Permissions":""";
        var badName = ForgejoConfigs.Parse(prefix + """{"read_api":"read"}}""", "forgejo.json");
        var badLevel = ForgejoConfigs.Parse(prefix + """{"issue":"admin"}}""", "forgejo.json");
        var numeric = ForgejoConfigs.Parse(prefix + """{"issue":"2"}}""", "forgejo.json");
        var nul = ForgejoConfigs.Parse(prefix + """{"issue":null}}""", "forgejo.json");

        badName.AssertErrorsContainCode(ForgejoErrorCodes.Config);
        badLevel.AssertErrorsContainCode(ForgejoErrorCodes.Config);
        numeric.AssertErrorsContainCode(ForgejoErrorCodes.Config);
        nul.AssertErrorsContainCode(ForgejoErrorCodes.Config);
    }
}
