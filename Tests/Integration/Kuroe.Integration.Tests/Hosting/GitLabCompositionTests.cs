using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.Runner.GitLab;
using ErrorOr;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.FlowIntegration.Flow;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>GitLab 按需扩展：配置后工具与节点同时可用，未配置时不出现。</summary>
public sealed class GitLabCompositionTests
{
    private static readonly string Root = FixedTestRoot.Of("gitlab-integration-tests");

    [Fact(DisplayName = "未配置 GitLab 时工具定义与节点能力都不出现")]
    public void WithoutConfigurationGitLabStaysAbsent()
    {
        InMemoryWorkspaceFiles files = new();
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Null(composition.GitLab);
        Assert.Null(composition.GitLabClient);
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("gitlab/", StringComparison.Ordinal));

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
    }

    [Fact(DisplayName = "配置 GitLab 后工具定义与图节点能力可用且解码器已登记")]
    public void WithConfigurationToolsAndNodeAreAvailable()
    {
        InMemoryWorkspaceFiles files = new();
        files.AddFile(
            Path.Combine(Root, ".kuroe", "config", "gitlab.json"),
            """{"TokenEnvironment":"KUROE_GITLAB_ACCESS_TOKEN"}""");
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.NotNull(composition.GitLab);
        Assert.NotNull(composition.GitLabClient);
        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "gitlab/read/GetProject");

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(composition);
        Assert.False(flows.IsError, flows.ErrorsText());
        Assert.Contains(
            composition.ReportDecoders.Decoders,
            decoder => decoder.Executor == GitLabExecutionReports.Executor);
    }

    [Fact(DisplayName = "配置权限后只注册权限范围内的 GitLab 工具")]
    public void PermissionsLimitToolsAndNode()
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
        var services = new ServiceCollection();
        services.AddLogging();
        KuroeComposition composition = Compose(services, files);

        Assert.Contains(composition.ToolDefinitions, definition => definition.Path.Value == "gitlab/read/GetProject");
        Assert.DoesNotContain(composition.ToolDefinitions, definition => definition.Path.Value.StartsWith("gitlab/write/", StringComparison.Ordinal));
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
                ReadEnvironment = _ => "glpat-test-token",
                GitLabTransport = new FakeTransport(),
            });
        Assert.False(result.IsError, result.ErrorsText());
        return result.Value;
    }

    private sealed class FakeTransport : IGitLabApiTransport
    {
        public Task<ErrorOr<GitLabApiResponse>> SendAsync(
            GitLabApiRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((ErrorOr<GitLabApiResponse>)new GitLabApiResponse(200, "{}"));
    }
}
