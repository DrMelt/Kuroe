using ErrorOr;
using Kuroe.Host.Ability.GitLab;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>组合根按 gitlab.json 是否配置按需启用 GitLab 工具。</summary>
public sealed class GitLabCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("gitlab-composition-tests");

    [Fact(DisplayName = "未配置 gitlab.json 时不注册 GitLab 工具且客户端为空")]
    public void NoGitLabConfigLeavesGitLabToolsOut()
    {
        InMemoryWorkspaceFiles files = new();
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Null(result.Value.GitLab);
        Assert.Null(result.Value.GitLabClient);
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value.StartsWith("gitlab/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "配置 gitlab.json 时注册 GitLab 工具并建立客户端")]
    public void GitLabConfigRegistersToolsAndClient()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitlab.json"),
            """{"TokenEnvironment":"KUROE_GITLAB_ACCESS_TOKEN"}""");
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.NotNull(result.Value.GitLab);
        Assert.NotNull(result.Value.GitLabClient);
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitlab/read/GetProject");
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitlab/write/CreateMergeRequest");
    }

    [Fact(DisplayName = "声明权限后只注册权限范围内的工具")]
    public void PermissionsLimitRegisteredTools()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitlab.json"),
            """
            {
              "TokenEnvironment": "KUROE_GITLAB_ACCESS_TOKEN",
              "Permissions": { "read_api": "read" }
            }
            """);
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitlab/read/GetProject");
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitlab/read/ListIssues");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitlab/write/CreateIssue");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitlab/write/CreateMergeRequest");
    }

    [Fact(DisplayName = "配置 gitlab.json 但缺少访问令牌环境变量时启动失败")]
    public void MissingTokenFailsStartup()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitlab.json"),
            """{"TokenEnvironment":"KUROE_GITLAB_ACCESS_TOKEN"}""");

        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport(), readEnvironment: _ => null);

        result.AssertErrorCode(GitLabErrorCodes.Config);
    }

    private static ErrorOr<KuroeComposition> Compose(
        InMemoryWorkspaceFiles files,
        IGitLabApiTransport transport,
        Func<string, string?>? readEnvironment = null)
    {
        var services = new ServiceCollection();
        return services.AddKuroeComposition(
            KuroePaths.At(Root),
            new KuroeCompositionOptions
            {
                Files = files,
                Time = TestTime.Clock(),
                GitLabTransport = transport,
                ReadEnvironment = readEnvironment ?? (_ => "glpat-test-token"),
            });
    }

    private sealed class FakeTransport : IGitLabApiTransport
    {
        public Task<ErrorOr<GitLabApiResponse>> SendAsync(
            GitLabApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<GitLabApiResponse>)new GitLabApiResponse(200, "{}"));
    }
}
