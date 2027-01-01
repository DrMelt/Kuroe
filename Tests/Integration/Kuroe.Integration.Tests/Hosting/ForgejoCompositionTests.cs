using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Runner.Forgejo;
using ErrorOr;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.FlowIntegration.Flow;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>Forgejo 按需扩展：配置后工具与节点同时可用，未配置时不出现。</summary>
public sealed class ForgejoCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("forgejo-integration-tests");

    [Fact(DisplayName = "未配置 Forgejo 时工具定义与节点能力都不出现")]
    public void WithoutConfigurationForgejoStaysAbsent()
    {
        InMemoryWorkspaceFiles files = new();
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Null(composition.Forgejo);
        Assert.Null(composition.ForgejoClient);
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("forgejo/", StringComparison.Ordinal));

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
    }

    [Fact(DisplayName = "配置 Forgejo 后工具定义与图节点能力可用且解码器已登记")]
    public void WithConfigurationToolsAndNodeAreAvailable()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "forgejo.json"),
            """{"TokenEnvironment":"KUROE_FORGEJO_ACCESS_TOKEN","ApiBaseAddress":"https://codeberg.org/api/v1/"}""");
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.NotNull(composition.Forgejo);
        Assert.NotNull(composition.ForgejoClient);
        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "forgejo/read/GetRepository");

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
        Assert.Contains(
            composition.ReportDecoders.Decoders,
            decoder => decoder.Executor == ForgejoExecutionReports.Executor);
    }

    [Fact(DisplayName = "配置权限后只注册权限范围内的 Forgejo 工具")]
    public void PermissionsLimitToolsAndNode()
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
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "forgejo/read/ListIssues");
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("forgejo/write/", StringComparison.Ordinal));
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
                ReadEnvironment = _ => "forgejo-test-token",
                ForgejoTransport = new FakeTransport(),
            });
        Assert.False(result.IsError, result.ErrorsText());
        return result.Value;
    }

    private sealed class FakeTransport : IForgejoApiTransport
    {
        public Task<ErrorOr<ForgejoApiResponse>> SendAsync(
            ForgejoApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<ForgejoApiResponse>)new ForgejoApiResponse(200, "{}"));
    }
}
