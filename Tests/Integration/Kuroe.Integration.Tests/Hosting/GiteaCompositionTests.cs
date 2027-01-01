using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Runner.Gitea;
using ErrorOr;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.FlowIntegration.Flow;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>Gitea 按需扩展：配置后工具与节点同时可用，未配置时不出现。</summary>
public sealed class GiteaCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("gitea-integration-tests");

    [Fact(DisplayName = "未配置 Gitea 时工具定义与节点能力都不出现")]
    public void WithoutConfigurationGiteaStaysAbsent()
    {
        InMemoryWorkspaceFiles files = new();
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Null(composition.Gitea);
        Assert.Null(composition.GiteaClient);
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("gitea/", StringComparison.Ordinal));

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
    }

    [Fact(DisplayName = "配置 Gitea 后工具定义与图节点能力可用且解码器已登记")]
    public void WithConfigurationToolsAndNodeAreAvailable()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitea.json"),
            """{"TokenEnvironment":"KUROE_GITEA_ACCESS_TOKEN","ApiBaseAddress":"https://gitea.example.invalid/api/v1/"}""");
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.NotNull(composition.Gitea);
        Assert.NotNull(composition.GiteaClient);
        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "gitea/read/GetRepository");

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
        Assert.Contains(
            composition.ReportDecoders.Decoders,
            decoder => decoder.Executor == GiteaExecutionReports.Executor);
    }

    [Fact(DisplayName = "配置权限后只注册权限范围内的 Gitea 工具")]
    public void PermissionsLimitToolsAndNode()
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
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "gitea/read/ListIssues");
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("gitea/write/", StringComparison.Ordinal));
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
                ReadEnvironment = _ => "gitea-test-token",
                GiteaTransport = new FakeTransport(),
            });
        Assert.False(result.IsError, result.ErrorsText());
        return result.Value;
    }

    private sealed class FakeTransport : IGiteaApiTransport
    {
        public Task<ErrorOr<GiteaApiResponse>> SendAsync(
            GiteaApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<GiteaApiResponse>)new GiteaApiResponse(200, "{}"));
    }
}
