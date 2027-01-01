using ErrorOr;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.CatalogModel.FileSystem;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution;
using FileSystem;
using FileSystem.Contract;
using Kuroe.Kernel.Input.Runtime;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Runner.Llm.Execution;
using Kuroe.Host.Ability.Runner.Llm.SessionState;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Serialization.Json;
using Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Implementation.Command.Json;
using Kuroe.Host.Ability.Tool.Implementation.ContractTool;
using Kuroe.Host.Ability.Tool.Implementation.Dotnet;
using Kuroe.Host.Ability.Tool.Implementation.File;
using Kuroe.Host.Ability.Tool.Implementation.Git;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Ability.Tool.Implementation.Time;
using Kuroe.Host.Ability.Tool.Implementation.ToolSchema;
using Kuroe.Host.Ability.Tool.Implementation.GitHub;
using Kuroe.Host.Ability.GitHub;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.Tool.Implementation.GitLab;
using Kuroe.Host.Ability.GitLab;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Ability.Tool.Implementation.Forgejo;
using Kuroe.Host.Ability.Forgejo;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Tool.Implementation.Gitea;
using Kuroe.Host.Ability.Gitea;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Composition.Tool;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Composition.TaskModel;

namespace Kuroe.Host.Composition;

/// <summary>Kuroe.Host.Composition 装配入口，只装配中性基础设施与任务运行时。具体流程由各自的装配入口并入。</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>装配配置、目录、基础工具、任务运行时与持久化，失败时返回启动期的全部错误。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="paths">工作目录及其下的配置路径。</param>
    /// <param name="options">装配选项。</param>
    /// <returns>装配产物，其中的启动信息用于宿主注册日志输出，工具集可继续并入工具。</returns>
    public static ErrorOr<KuroeComposition> AddKuroeComposition(
        this IServiceCollection services,
        KuroePaths paths,
        KuroeCompositionOptions? options = null)
    {
        KuroeCompositionOptions coreOptions = options ?? new KuroeCompositionOptions();
        TimeProvider time = coreOptions.Time ?? TimeProvider.System;
        IWorkspaceFiles files = coreOptions.Files ?? new SystemWorkspaceFiles();
        Func<string, ITaskLeaseStore> leaseStores =
            coreOptions.LeaseStores ?? (directory => new FileTaskLeaseStore(directory));
        ErrorOr<SettingsProvider> settings = SettingsProvider.Create(paths, files);
        if (settings.IsError)
        {
            return settings.ErrorsOrEmptyList;
        }

        ErrorOr<CatalogService> catalog = CatalogService.Create(new CatalogStore(paths.CatalogFile, paths.WorkingDirectory, files));
        if (catalog.IsError)
        {
            return catalog.ErrorsOrEmptyList;
        }

        ToolConfigFormats formats = new();
        CommandToolConfigs.RegisterInto(formats);
        McpToolConfigs.RegisterInto(formats);
        GitHubToolConfigs.RegisterInto(formats);
        GitLabToolConfigs.RegisterInto(formats);
        ForgejoToolConfigs.RegisterInto(formats);
        GiteaToolConfigs.RegisterInto(formats);

        ErrorOr<IReadOnlyList<ToolConfigDocument>> documents =
            ToolConfigDocuments.Read(formats, files, paths.ConfigDirectory);
        if (documents.IsError)
        {
            return documents.ErrorsOrEmptyList;
        }

        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(formats, documents.Value, new ToolConfigContext(paths.WorkingDirectory));
        if (loaded.IsError)
        {
            return loaded.ErrorsOrEmptyList;
        }

        IReadOnlyList<ConfiguredTool> configuredTools = loaded.Value.Tools;
        IReadOnlyList<McpServerDefinition> mcpServers =
            [.. loaded.Value.Sections.OfType<McpServersConfig>().SelectMany(section => section.Servers)];
        GitHubAppConfig? gitHub = loaded.Value.Sections.OfType<GitHubConfigSection>().Select(section => section.App).FirstOrDefault();
        IGitHubApiClient? gitHubClient = null;
        IGitHubApiTransport? gitHubTransport = null;
        if (gitHub is not null)
        {
            Func<string, string?> readEnvironment = coreOptions.ReadEnvironment ?? Environment.GetEnvironmentVariable;
            string? privateKey = readEnvironment(gitHub.PrivateKeyEnvironment);
            if (string.IsNullOrWhiteSpace(privateKey))
            {
                return [GitHubErrors.Config($"缺少 GitHub App 私钥，请设置环境变量 {gitHub.PrivateKeyEnvironment}。")];
            }

            gitHubTransport = coreOptions.GitHubTransport ?? new GitHubHttpTransport(gitHub.BaseAddress);
            GitHubInstallationTokenProvider tokenProvider = new(
                gitHub,
                () => privateKey,
                gitHubTransport,
                time);
            gitHubClient = new GitHubApiClient(tokenProvider, gitHubTransport);
        }

        GitLabAppConfig? gitLab = loaded.Value.Sections.OfType<GitLabConfigSection>().Select(section => section.App).FirstOrDefault();
        IGitLabApiClient? gitLabClient = null;
        IGitLabApiTransport? gitLabTransport = null;
        if (gitLab is not null)
        {
            Func<string, string?> readEnvironment = coreOptions.ReadEnvironment ?? Environment.GetEnvironmentVariable;
            string? accessToken = readEnvironment(gitLab.TokenEnvironment);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return [GitLabErrors.Config($"缺少 GitLab 访问令牌，请设置环境变量 {gitLab.TokenEnvironment}。")];
            }

            gitLabTransport = coreOptions.GitLabTransport ?? new GitLabHttpTransport(gitLab.BaseAddress);
            GitLabAccessTokenProvider tokenProvider = new(() => accessToken, gitLab.TokenEnvironment);
            gitLabClient = new GitLabApiClient(tokenProvider, gitLabTransport);
        }

        ForgejoAppConfig? forgejo = loaded.Value.Sections.OfType<ForgejoConfigSection>().Select(section => section.App).FirstOrDefault();
        IForgejoApiClient? forgejoClient = null;
        IForgejoApiTransport? forgejoTransport = null;
        if (forgejo is not null)
        {
            Func<string, string?> readEnvironment = coreOptions.ReadEnvironment ?? Environment.GetEnvironmentVariable;
            string? accessToken = readEnvironment(forgejo.TokenEnvironment);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return [ForgejoErrors.Config($"缺少 Forgejo 访问令牌，请设置环境变量 {forgejo.TokenEnvironment}。")];
            }

            forgejoTransport = coreOptions.ForgejoTransport ?? new ForgejoHttpTransport(forgejo.BaseAddress);
            ForgejoAccessTokenProvider tokenProvider = new(() => accessToken, forgejo.TokenEnvironment);
            forgejoClient = new ForgejoApiClient(tokenProvider, forgejoTransport);
        }

        GiteaAppConfig? gitea = loaded.Value.Sections.OfType<GiteaConfigSection>().Select(section => section.App).FirstOrDefault();
        IGiteaApiClient? giteaClient = null;
        IGiteaApiTransport? giteaTransport = null;
        if (gitea is not null)
        {
            Func<string, string?> readEnvironment = coreOptions.ReadEnvironment ?? Environment.GetEnvironmentVariable;
            string? accessToken = readEnvironment(gitea.TokenEnvironment);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return [GiteaErrors.Config($"缺少 Gitea 访问令牌，请设置环境变量 {gitea.TokenEnvironment}。")];
            }

            giteaTransport = coreOptions.GiteaTransport ?? new GiteaHttpTransport(gitea.BaseAddress);
            GiteaAccessTokenProvider tokenProvider = new(() => accessToken, gitea.TokenEnvironment);
            giteaClient = new GiteaApiClient(tokenProvider, giteaTransport);
        }

        InputChannelRegistry inputs = new();
        FlowTemplateCatalog flowTemplates = new([]);
        ExecutionReportDecoderCatalog reportDecoders = new();
        KuroeComposition composition = new(
            services,
            configuredTools,
            new KuroeStartup(settings.Value.Current.Runtime.LogLevel),
            files,
            paths,
            coreOptions.PersistTasks,
            inputs,
            flowTemplates,
            reportDecoders,
            time,
            mcpServers,
            gitHub,
            gitHubClient,
            gitLab,
            gitLabClient,
            forgejo,
            forgejoClient,
            gitea,
            giteaClient);

        List<IToolSource> definitionSources =
        [
            new FileToolSource(files, paths.WorkingDirectory),
            new GitToolSource(paths.WorkingDirectory),
            new DotnetToolSource(paths.WorkingDirectory),
            new ConfiguredToolSource(configuredTools),
            new TimeToolSource(time),
            .. gitHubClient is null ? Array.Empty<IToolSource>() : [new GitHubToolSource(gitHubClient, gitHub?.GrantedPermissions)],
            .. gitLabClient is null ? Array.Empty<IToolSource>() : [new GitLabToolSource(gitLabClient, gitLab?.GrantedPermissions)],
            .. forgejoClient is null ? Array.Empty<IToolSource>() : [new ForgejoToolSource(forgejoClient, forgejo?.GrantedPermissions)],
            .. giteaClient is null ? Array.Empty<IToolSource>() : [new GiteaToolSource(giteaClient, gitea?.GrantedPermissions)],
        ];
        ErrorOr<Success> definitionTools = composition.AddToolSources(definitionSources);
        if (definitionTools.IsError)
        {
            return definitionTools.ErrorsOrEmptyList;
        }

        services.AddSingleton(paths);
        services.AddSingleton(files);
        services.AddSingleton(time);
        services.AddSingleton(leaseStores);
        services.AddSingleton(settings.Value);
        services.AddSingleton(catalog.Value);
        services.AddSingleton<IModelAccess>(catalog.Value);
        services.AddSingleton(configuredTools);
        services.AddSingleton(flowTemplates);
        services.AddSingleton<IFlowTemplateCatalog>(flowTemplates);
        services.AddSingleton(reportDecoders);
        if (gitHub is not null)
        {
            services.AddSingleton(gitHub);
        }

        if (gitHubClient is not null)
        {
            services.AddSingleton(gitHubClient);
        }

        if (gitHubTransport is not null)
        {
            services.AddSingleton(gitHubTransport);
        }

        if (gitLab is not null)
        {
            services.AddSingleton(gitLab);
        }

        if (gitLabClient is not null)
        {
            services.AddSingleton(gitLabClient);
        }

        if (gitLabTransport is not null)
        {
            services.AddSingleton(gitLabTransport);
        }

        if (forgejo is not null)
        {
            services.AddSingleton(forgejo);
        }

        if (forgejoClient is not null)
        {
            services.AddSingleton(forgejoClient);
        }

        if (forgejoTransport is not null)
        {
            services.AddSingleton(forgejoTransport);
        }

        if (gitea is not null)
        {
            services.AddSingleton(gitea);
        }

        if (giteaClient is not null)
        {
            services.AddSingleton(giteaClient);
        }

        if (giteaTransport is not null)
        {
            services.AddSingleton(giteaTransport);
        }

        ModelService modelService = new(settings.Value, catalog.Value);
        services.AddSingleton(modelService);

        ExecutionIndex executions = new();
        TaskRegistry taskRegistry = new(executions, inputs);
        ErrorOr<Success> registered = RegisterTools(
            services,
            composition,
            flowTemplates,
            settings.Value,
            catalog.Value,
            modelService,
            taskRegistry,
            executions,
            time,
            reportDecoders);
        if (registered.IsError)
        {
            return registered.ErrorsOrEmptyList;
        }

        IMcpServerConnector mcpConnector =
            coreOptions.McpConnector ?? new McpServerConnector(time, NullLoggerFactory.Instance);
        McpToolProvider mcpTools = new(composition.McpServers, mcpConnector, time);

        ToolJson toolJson = new();
        KuroeToolFactory toolFactory = new(
            composition.ToolRegistry,
            composition.ToolFacePolicy,
            paths,
            files,
            mcpTools);
        SessionFactory sessions = new(catalog.Value, toolFactory, toolJson, time);
        LlmExecutionRunnerFactory llmRunner = new(sessions);
        composition.AttachLlmRunner(llmRunner);

        services.AddSingleton(composition.ToolRegistry);
        services.AddSingleton(composition.ToolFacePolicy);
        services.AddSingleton(mcpConnector);
        services.AddSingleton(mcpTools);
        services.AddSingleton(composition.McpServers);
        services.AddSingleton<IToolJson>(toolJson);
        services.AddSingleton<IToolFactory>(toolFactory);
        services.AddSingleton(_ => sessions);
        services.AddSingleton<IExecutionRunnerFactory>(llmRunner);
        services.AddSingleton(sp => ToolSet.ForDisplay(
            sp.GetRequiredService<ToolRegistry>().Definitions,
            toolJson));
        services.AddSingleton<ExecutionDispatcher>();
        services.AddSingleton(sp => new ExecutionRuntime(
            sp.GetRequiredService<ExecutionDispatcher>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IExecutionRuntime>(sp => sp.GetRequiredService<ExecutionRuntime>());
        services.AddSingleton<IExecutionOwnerIndex>(executions);
        services.AddSingleton<IExecutionIndex>(executions);
        services.AddSingleton<ITaskExecutionGateway>(sp => new TaskExecutionGateway(
            executions,
            sp.GetRequiredService<IExecutionRuntime>()));
        services.AddSingleton<IInputChannel>(inputs);
        services.AddSingleton<IInputDelivery>(inputs);
        services.AddSingleton<ITaskIdSource, GuidTaskIdSource>();
        services.AddSingleton(sp => new TaskRecordSerializationMapper([.. sp.GetServices<IFlowRecordCodec>()]));
        services.AddSingleton<ITaskRecordCodec>(sp => new TaskRecordCodec(
            sp.GetRequiredService<TaskRecordSerializationMapper>()));
        services.AddSingleton(sp => new FlowProviderSource(sp.GetServices<FlowProvider>()));
        services.AddSingleton<IFlowProviderSource>(sp => sp.GetRequiredService<FlowProviderSource>());
        services.AddSingleton(sp => new FlowRuntime(
            sp.GetRequiredService<IExecutionRuntime>()));
        services.AddSingleton<IFlowRuntime>(sp => sp.GetRequiredService<FlowRuntime>());
        services.AddSingleton(sp => TaskDomainComposition.Create(
            taskRegistry,
            sp.GetRequiredService<IExecutionRuntime>(),
            sp.GetRequiredService<IFlowRuntime>(),
            sp.GetRequiredService<IFlowProviderSource>(),
            sp.GetRequiredService<ITaskIdSource>(),
            sp.GetRequiredService<TimeProvider>(),
            coreOptions.PersistTasks,
            coreOptions.PersistTasks ? paths.RecordsDirectory : null,
            coreOptions.PersistTasks ? sp.GetRequiredService<ITaskRecordCodec>() : null,
            files,
            leaseStores));
        services.AddSingleton(sp => sp.GetRequiredService<TaskDomain>().Pendings);
        if (coreOptions.PersistTasks)
        {
            services.AddSingleton(sp =>
                sp.GetRequiredService<TaskDomain>().Records
                ?? throw new InvalidOperationException("任务域未建立写盘协调。"));
            services.AddSingleton(sp =>
                sp.GetRequiredService<TaskDomain>().Restore
                ?? throw new InvalidOperationException("任务域未建立恢复服务。"));
        }

        services.AddSingleton(sp => new TaskService(sp.GetRequiredService<TaskDomain>().Actions));
        services.AddSingleton<ITaskControl>(sp => sp.GetRequiredService<TaskService>());
        services.AddSingleton<ILlmConversationReader, LlmConversationReader>();

        return composition;
    }

    /// <summary>装配运行期工具源并注册：状态查询工具、契约工具与 schema 查询工具按定义校验重复。</summary>
    private static ErrorOr<Success> RegisterTools(
        IServiceCollection services,
        KuroeComposition composition,
        FlowTemplateCatalog flowTemplates,
        SettingsProvider settings,
        CatalogService catalog,
        ModelService models,
        TaskRegistry taskRegistry,
        ExecutionIndex executions,
        TimeProvider time,
        ExecutionReportDecoderCatalog reportDecoders)
    {
        TaskSnapshotReader taskReader = new(taskRegistry);
        KuroeInfoToolSource info = new(
            taskReader,
            new ToolCatalogView(catalog, models),
            flowTemplates,
            settings,
            time,
            reportDecoders);

        ErrorOr<Success> added = composition.AddToolSources([info, new ContractToolSource(), new SchemaToolSource()]);
        if (added.IsError)
        {
            return added;
        }

        ErrorOr<Success> face = composition.AddToolFaceAdditions([SchemaTool.Definition.Path]);
        if (face.IsError)
        {
            return face;
        }

        services.AddSingleton(executions);
        services.AddSingleton(taskRegistry);
        services.AddSingleton<ITaskChangeSource>(taskRegistry);
        services.AddSingleton<ITaskReader>(taskReader);

        return Result.Success;
    }
}