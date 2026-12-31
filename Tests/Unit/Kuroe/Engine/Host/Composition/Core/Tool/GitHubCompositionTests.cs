using ErrorOr;
using Kuroe.Host.Ability.GitHub;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>组合根按 github.json 是否配置按需启用 GitHub 工具。</summary>
public sealed class GitHubCompositionTests
{
    [Fact(DisplayName = "未配置 github.json 时不注册 GitHub 工具且客户端为空")]
    public void NoGitHubConfigLeavesGitHubToolsOut()
    {
        InMemoryWorkspaceFiles files = new();
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Null(result.Value.GitHub);
        Assert.Null(result.Value.GitHubClient);
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value.StartsWith("github/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "配置 github.json 时注册 GitHub 工具并建立客户端")]
    public void GitHubConfigRegistersToolsAndClient()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "github.json"),
            """{"AppId":"1","PrivateKeyEnvironment":"KUROE_GITHUB_APP_PRIVATE_KEY"}""");
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.NotNull(result.Value.GitHub);
        Assert.NotNull(result.Value.GitHubClient);
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "github/read/GetRepository");
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "github/write/CreateCheckRun");
    }

    [Fact(DisplayName = "声明权限后只注册权限范围内的工具")]
    public void PermissionsLimitRegisteredTools()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "github.json"),
            """
            {
              "AppId": "1",
              "PrivateKeyEnvironment": "KUROE_GITHUB_APP_PRIVATE_KEY",
              "Permissions": { "contents": "read", "issues": "read" }
            }
            """);
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "github/read/GetRepository");
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "github/read/ListIssues");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "github/write/CreateIssue");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "github/write/CreateCheckRun");
    }

    [Fact(DisplayName = "配置 github.json 但缺少私钥环境变量时启动失败")]
    public void MissingPrivateKeyFailsStartup()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "github.json"),
            """{"AppId":"1","PrivateKeyEnvironment":"KUROE_GITHUB_APP_PRIVATE_KEY"}""");

        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport(), readEnvironment: _ => null);

        result.AssertErrorCode(GitHubErrorCodes.Config);
    }

    private static readonly string Root = FixedTestRoot.Of("github-composition-tests");

    private static ErrorOr<KuroeComposition> Compose(
        InMemoryWorkspaceFiles files,
        IGitHubApiTransport transport,
        Func<string, string?>? readEnvironment = null)
    {
        var services = new ServiceCollection();
        return services.AddKuroeComposition(
            KuroePaths.At(Root),
            new KuroeCompositionOptions
            {
                Files = files,
                Time = TestTime.Clock(),
                GitHubTransport = transport,
                ReadEnvironment = readEnvironment ?? (_ => "-----BEGIN PRIVATE KEY-----\nMIIB\n-----END PRIVATE KEY-----"),
            });
    }

    private sealed class FakeTransport : IGitHubApiTransport
    {
        public Task<ErrorOr<GitHubApiResponse>> SendAsync(
            GitHubApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<GitHubApiResponse>)new GitHubApiResponse(200, "{}"));
    }
}
