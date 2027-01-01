using ErrorOr;
using Kuroe.Host.Ability.Gitea;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>组合根按 gitea.json 是否配置按需启用 Gitea 工具。</summary>
public sealed class GiteaCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("gitea-composition-tests");

    [Fact(DisplayName = "未配置 gitea.json 时不注册 Gitea 工具且客户端为空")]
    public void NoGiteaConfigLeavesGiteaToolsOut()
    {
        InMemoryWorkspaceFiles files = new();
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Null(result.Value.Gitea);
        Assert.Null(result.Value.GiteaClient);
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value.StartsWith("gitea/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "配置 gitea.json 时注册 Gitea 工具并建立客户端")]
    public void GiteaConfigRegistersToolsAndClient()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitea.json"),
            """{"TokenEnvironment":"KUROE_GITEA_ACCESS_TOKEN","ApiBaseAddress":"https://gitea.example.invalid/api/v1/"}""");
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.NotNull(result.Value.Gitea);
        Assert.NotNull(result.Value.GiteaClient);
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitea/read/GetRepository");
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitea/write/CreateCommitStatus");
    }

    [Fact(DisplayName = "声明权限后只注册权限范围内的工具")]
    public void PermissionsLimitRegisteredTools()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitea.json"),
            """
            {
              "TokenEnvironment": "KUROE_GITEA_ACCESS_TOKEN",
              "ApiBaseAddress": "https://gitea.example.invalid/api/v1/",
              "Permissions": { "issue": "read" }
            }
            """);
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitea/read/ListIssues");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitea/read/GetRepository");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "gitea/write/CreateIssue");
    }

    [Fact(DisplayName = "配置 gitea.json 但缺少访问令牌环境变量时启动失败")]
    public void MissingTokenFailsStartup()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitea.json"),
            """{"TokenEnvironment":"KUROE_GITEA_ACCESS_TOKEN","ApiBaseAddress":"https://gitea.example.invalid/api/v1/"}""");

        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport(), readEnvironment: _ => null);

        result.AssertErrorCode(GiteaErrorCodes.Config);
    }

    private static ErrorOr<KuroeComposition> Compose(
        InMemoryWorkspaceFiles files,
        IGiteaApiTransport transport,
        Func<string, string?>? readEnvironment = null)
    {
        var services = new ServiceCollection();
        return services.AddKuroeComposition(
            KuroePaths.At(Root),
            new KuroeCompositionOptions
            {
                Files = files,
                Time = TestTime.Clock(),
                GiteaTransport = transport,
                ReadEnvironment = readEnvironment ?? (_ => "gitea-test-token"),
            });
    }

    private sealed class FakeTransport : IGiteaApiTransport
    {
        public Task<ErrorOr<GiteaApiResponse>> SendAsync(
            GiteaApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<GiteaApiResponse>)new GiteaApiResponse(200, "{}"));
    }
}
