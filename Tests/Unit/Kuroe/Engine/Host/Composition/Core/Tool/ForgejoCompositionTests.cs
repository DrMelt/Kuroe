using ErrorOr;
using Kuroe.Host.Ability.Forgejo;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>组合根按 forgejo.json 是否配置按需启用 Forgejo 工具。</summary>
public sealed class ForgejoCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("forgejo-composition-tests");

    [Fact(DisplayName = "未配置 forgejo.json 时不注册 Forgejo 工具且客户端为空")]
    public void NoForgejoConfigLeavesForgejoToolsOut()
    {
        InMemoryWorkspaceFiles files = new();
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Null(result.Value.Forgejo);
        Assert.Null(result.Value.ForgejoClient);
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value.StartsWith("forgejo/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "配置 forgejo.json 时注册 Forgejo 工具并建立客户端")]
    public void ForgejoConfigRegistersToolsAndClient()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "forgejo.json"),
            """{"TokenEnvironment":"KUROE_FORGEJO_ACCESS_TOKEN","ApiBaseAddress":"https://codeberg.org/api/v1/"}""");
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.NotNull(result.Value.Forgejo);
        Assert.NotNull(result.Value.ForgejoClient);
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "forgejo/read/GetRepository");
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "forgejo/write/CreateCommitStatus");
    }

    [Fact(DisplayName = "声明权限后只注册权限范围内的工具")]
    public void PermissionsLimitRegisteredTools()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "forgejo.json"),
            """
            {
              "TokenEnvironment": "KUROE_FORGEJO_ACCESS_TOKEN",
              "ApiBaseAddress": "https://codeberg.org/api/v1/",
              "Permissions": { "issue": "read" }
            }
            """);
        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport());

        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Contains(result.Value.ToolDefinitions, definition => definition.Path.Value == "forgejo/read/ListIssues");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "forgejo/read/GetRepository");
        Assert.DoesNotContain(result.Value.ToolDefinitions, definition => definition.Path.Value == "forgejo/write/CreateIssue");
    }

    [Fact(DisplayName = "配置 forgejo.json 但缺少访问令牌环境变量时启动失败")]
    public void MissingTokenFailsStartup()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "forgejo.json"),
            """{"TokenEnvironment":"KUROE_FORGEJO_ACCESS_TOKEN","ApiBaseAddress":"https://codeberg.org/api/v1/"}""");

        ErrorOr<KuroeComposition> result = Compose(files, new FakeTransport(), readEnvironment: _ => null);

        result.AssertErrorCode(ForgejoErrorCodes.Config);
    }

    private static ErrorOr<KuroeComposition> Compose(
        InMemoryWorkspaceFiles files,
        IForgejoApiTransport transport,
        Func<string, string?>? readEnvironment = null)
    {
        var services = new ServiceCollection();
        return services.AddKuroeComposition(
            KuroePaths.At(Root),
            new KuroeCompositionOptions
            {
                Files = files,
                Time = TestTime.Clock(),
                ForgejoTransport = transport,
                ReadEnvironment = readEnvironment ?? (_ => "forgejo-test-token"),
            });
    }

    private sealed class FakeTransport : IForgejoApiTransport
    {
        public Task<ErrorOr<ForgejoApiResponse>> SendAsync(
            ForgejoApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<ForgejoApiResponse>)new ForgejoApiResponse(200, "{}"));
    }
}
