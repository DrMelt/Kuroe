using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.Runner.GitHub;
using ErrorOr;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.Configuration.FileSystem;

using Kuroe.Host.FlowIntegration.Flow;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>GitHub 按需扩展：配置后工具与节点同时可用，未配置时不出现。</summary>
public sealed class GitHubCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("github-integration-tests");

    [Fact(DisplayName = "未配置 GitHub 时工具定义与节点能力都不出现")]
    public void WithoutConfigurationGitHubStaysAbsent()
    {
        InMemoryWorkspaceFiles files = new();
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Null(composition.GitHub);
        Assert.Null(composition.GitHubClient);
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("github/", StringComparison.Ordinal));

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
    }

    [Fact(DisplayName = "配置 GitHub 后工具定义与图节点能力可用且解码器已登记")]
    public void WithConfigurationToolsAndNodeAreAvailable()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "github.json"),
            """{"AppId":"1","PrivateKeyEnvironment":"KEY"}""");
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.NotNull(composition.GitHub);
        Assert.NotNull(composition.GitHubClient);
        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "github/read/GetRepository");

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
        Assert.Contains(
            composition.ReportDecoders.Decoders,
            decoder => decoder.Executor == GitHubExecutionReports.Executor);
    }

    [Fact(DisplayName = "配置权限后只注册权限范围内的 GitHub 工具")]
    public void PermissionsLimitToolsAndNode()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "github.json"),
            """
            {
              "AppId": "1",
              "PrivateKeyEnvironment": "KEY",
              "Permissions": { "contents": "read" }
            }
            """);
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "github/read/GetRepository");
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("github/write/", StringComparison.Ordinal));
    }

    private static KuroeComposition Compose(IServiceCollection services, InMemoryWorkspaceFiles files)
    {
        ErrorOr<KuroeComposition> result = services.AddKuroeComposition(
            KuroePaths.At(Root),
            new KuroeCompositionOptions
            {
                Files = files,
                LeaseStores = new InMemoryTaskLeaseStores().Create,
                Time = TestTime.Clock(),
                ReadEnvironment = _ => "-----BEGIN PRIVATE KEY-----\nMIIB\n-----END PRIVATE KEY-----",
                GitHubTransport = new FakeTransport(),
            });
        Assert.False(result.IsError, result.ErrorsText());
        return result.Value;
    }

    private sealed class FakeTransport : IGitHubApiTransport
    {
        public Task<ErrorOr<GitHubApiResponse>> SendAsync(
            GitHubApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<GitHubApiResponse>)new GitHubApiResponse(200, "{}"));
    }
}
