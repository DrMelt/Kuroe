using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Tool;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.Execution.Contract.Report;
using Microsoft.Extensions.DependencyInjection;

namespace Kuroe.Host.Composition;

/// <summary>一次装配的产物：启动信息与可继续并入的工具集。宿主完成全部装配后再构建容器。</summary>
public sealed class KuroeComposition
{
    private readonly IServiceCollection _services;
    private readonly List<ToolDefinition> _definitions = [];

    private IExecutionRunnerFactory? _llmRunner;

    internal KuroeComposition(
        IServiceCollection services,
        IReadOnlyList<ConfiguredTool> configuredTools,
        KuroeStartup startup,
        IWorkspaceFiles files,
        KuroePaths paths,
        bool persistTasks,
        IInputChannel inputChannel,
        FlowTemplateCatalog flowTemplates,
        ExecutionReportDecoderCatalog reportDecoders,
        TimeProvider time,
        IReadOnlyList<McpServerDefinition> mcpServers,
        GitHubAppConfig? gitHub = null,
        IGitHubApiClient? gitHubClient = null,
        GitLabAppConfig? gitLab = null,
        IGitLabApiClient? gitLabClient = null,
        ForgejoAppConfig? forgejo = null,
        IForgejoApiClient? forgejoClient = null,
        GiteaAppConfig? gitea = null,
        IGiteaApiClient? giteaClient = null)
    {
        _services = services;
        ConfiguredTools = configuredTools;
        Startup = startup;
        Files = files;
        Paths = paths;
        PersistTasks = persistTasks;
        InputChannel = inputChannel;
        FlowTemplates = flowTemplates;
        ReportDecoders = reportDecoders;
        Time = time;
        McpServers = mcpServers;
        McpContracts = McpToolContracts.Create(mcpServers);
        GitHub = gitHub;
        GitHubClient = gitHubClient;
        GitLab = gitLab;
        GitLabClient = gitLabClient;
        Forgejo = forgejo;
        ForgejoClient = forgejoClient;
        Gitea = gitea;
        GiteaClient = giteaClient;
    }

    /// <summary>启动信息，其中的日志级别用于宿主注册日志输出。</summary>
    public KuroeStartup Startup { get; }

    /// <summary>本次装配使用的文件访问实现，后续并入的工具源共用它。</summary>
    public IWorkspaceFiles Files { get; }

    /// <summary>本次装配的工作目录路径。</summary>
    public KuroePaths Paths { get; }

    /// <summary>任务是否写存档并占用租约。</summary>
    public bool PersistTasks { get; }

    /// <summary>本次装配使用的输入登记，宿主与运行器共用同一实例。</summary>
    public IInputChannel InputChannel { get; }

    /// <summary>流程模板目录，流程实现装配时登记来源。</summary>
    public FlowTemplateCatalog FlowTemplates { get; }

    /// <summary>已装配的流程模板只读入口：流程实现装配之后，宿主按全部模板校验自身约定，只经共享契约读取。</summary>
    public IFlowTemplateCatalog TemplateCatalog => FlowTemplates;

    /// <summary>执行报告解码目录，执行器项目装配时按执行器身份登记解码器。</summary>
    public ExecutionReportDecoderCatalog ReportDecoders { get; }

    /// <summary>本次装配使用的时钟，容器注册与后续流程装配共用同一实例。</summary>
    public TimeProvider Time { get; }

    /// <summary>已校验的 MCP 服务定义，装配期只读取配置，执行时按工具白名单连接。</summary>
    public IReadOnlyList<McpServerDefinition> McpServers { get; }

    /// <summary>MCP 服务的装载期工具契约：stdio 服务以 mcp/&lt;服务名&gt; 为子树，root 可省略并默认取任务工作目录。</summary>
    public IReadOnlyList<ToolContract> McpContracts { get; }

    /// <summary>GitHub App 配置，未配置时为 null，此时不注册 GitHub 工具与节点。</summary>
    public GitHubAppConfig? GitHub { get; }

    /// <summary>GitHub API 客户端，未配置时为 null。</summary>
    public IGitHubApiClient? GitHubClient { get; }

    /// <summary>GitLab 配置，未配置时为 null，此时不注册 GitLab 工具与节点。</summary>
    public GitLabAppConfig? GitLab { get; }

    /// <summary>GitLab API 客户端，未配置时为 null。</summary>
    public IGitLabApiClient? GitLabClient { get; }

    /// <summary>Forgejo 配置，未配置时为 null，此时不注册 Forgejo 工具与节点。</summary>
    public ForgejoAppConfig? Forgejo { get; }

    /// <summary>Forgejo API 客户端，未配置时为 null。</summary>
    public IForgejoApiClient? ForgejoClient { get; }

    /// <summary>Gitea 配置，未配置时为 null，此时不注册 Gitea 工具与节点。</summary>
    public GiteaAppConfig? Gitea { get; }

    /// <summary>Gitea API 客户端，未配置时为 null。</summary>
    public IGiteaApiClient? GiteaClient { get; }

    /// <summary>运行期工具注册表，装配期并入工具源，运行期提供全量定义与按工具面过滤的可用定义。</summary>
    internal ToolRegistry ToolRegistry { get; } = new();

    /// <summary>工具面附加策略，装配期登记宿主附加的工具路径。</summary>
    internal ToolFacePolicy ToolFacePolicy { get; } = new();

    /// <summary>Llm 执行运行器工厂。</summary>
    public IExecutionRunnerFactory LlmRunner =>
        _llmRunner ?? throw new InvalidOperationException("装配尚未建立 Llm 执行运行器工厂。");

    /// <summary>已装载的配置命令工具。</summary>
    public IReadOnlyList<ConfiguredTool> ConfiguredTools { get; }

    /// <summary>记下 Llm 执行运行器工厂，只在装配内调用。</summary>
    internal void AttachLlmRunner(IExecutionRunnerFactory runner) => _llmRunner = runner;

    /// <summary>已并入的工具定义。</summary>
    public IReadOnlyList<ToolDefinition> ToolDefinitions => _definitions;

    /// <summary>把工具源并入工具集并注册，按函数路径与模型调用名校验重复。失败时不注册任何源。</summary>
    public ErrorOr<Success> AddToolSources(IEnumerable<IToolSource> sources)
    {
        List<IToolSource> incoming = [.. sources];
        ErrorOr<Success> added = AddToolDefinitions(incoming.SelectMany(source => source.Definitions));
        if (added.IsError)
        {
            return added;
        }

        foreach (IToolSource source in incoming)
        {
            _services.AddSingleton(source);
            ToolRegistry.Add(source);
        }

        return Result.Success;
    }

    /// <summary>登记每次执行附加到工具面的工具路径，路径必须指向已并入的工具定义。</summary>
    public ErrorOr<Success> AddToolFaceAdditions(IEnumerable<ToolPath> paths)
    {
        List<ToolPath> incoming = [.. paths];
        List<Error> missing =
        [
            .. incoming
                .Where(path => !_definitions.Any(definition => definition.Path == path))
                .Select(path => Error.Validation(
                    ErrorCodes.ToolFace,
                    $"工具面附加路径 {path.Value} 不在已注册工具定义中。")),
        ];
        if (missing.Count > 0)
        {
            return missing;
        }

        foreach (ToolPath path in incoming)
        {
            ToolFacePolicy.Add(path);
        }

        return Result.Success;
    }

    /// <summary>并入工具定义并按函数路径与模型调用名校验重复。</summary>
    public ErrorOr<Success> AddToolDefinitions(IEnumerable<ToolDefinition> definitions)
    {
        List<ToolDefinition> incoming = [.. definitions];
        List<ToolDefinition> all = [.. _definitions, .. incoming];

        List<ToolPath> duplicates = [.. all
            .GroupBy(definition => definition.Path)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];
        if (duplicates.Count > 0)
        {
            return duplicates.Select(path => ToolConfigErrors.Duplicate(path.Value)).ToList();
        }

        List<Error> conflicts = [.. all
            .GroupBy(definition => definition.Path.CallName.Value)
            .Where(group => group.Select(definition => definition.Path.Value).Distinct().Count() > 1)
            .Select(group => ToolConfigErrors.CallNameConflict(
                group.Key, [.. group.Select(definition => definition.Path.Value).Distinct()]))];
        if (conflicts.Count > 0)
        {
            return conflicts;
        }

        _definitions.AddRange(incoming);

        return Result.Success;
    }
}