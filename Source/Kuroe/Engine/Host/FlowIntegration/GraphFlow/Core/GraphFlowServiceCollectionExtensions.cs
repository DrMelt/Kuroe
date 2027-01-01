using ErrorOr;
using Kuroe.Flow.Catalog.Contract;
using Kuroe.Flow.Compilation;
using Kuroe.Flow.Control.Runtime.Engine;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Persistence.Serialization.Graph;
using Kuroe.Flow.Record.Contract;
using Kuroe.FlowDescription.Compilation;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Compilation.Contract.Flow;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Json;
using Kuroe.FlowDescription.Semantics;
using Kuroe.FlowDescription.Semantics.Contract;
using Kuroe.Host.Ability.Node.Command;
using Kuroe.Host.Ability.Node.Container;
using Kuroe.Host.Ability.Node.File;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Host.Ability.Runner.GitHub;
using Kuroe.Host.Ability.Node.GitHub;
using Kuroe.Host.Ability.Runner.GitLab;
using Kuroe.Host.Ability.Node.GitLab;
using Kuroe.Host.Ability.Runner.Forgejo;
using Kuroe.Host.Ability.Node.Forgejo;
using Kuroe.Host.Ability.Runner.Gitea;
using Kuroe.Host.Ability.Node.Gitea;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Host.FlowIntegration.HostInput;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Host.FlowIntegration.Library.FileSystem;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Microsoft.Extensions.DependencyInjection;
using Process;

namespace Kuroe.Host.FlowIntegration.GraphFlow;

/// <summary>图流程装配选项：节点类型、端口类型与命令节点的进程边界。</summary>
public sealed record GraphFlowOptions
{
    /// <summary>追加端口类型。未给出时只使用内置的 Text、Context 与 Signal。</summary>
    public Action<IPortTypeRegistry>? RegisterPortTypes { get; init; }

    /// <summary>追加节点类型描述。图流程固定注册 Container、Llm、FileRead、FileWrite 与 Command。</summary>
    public Action<INodeTypeDescriptionRegistry, GraphNodeCapabilities, FlowNodeExecutionRunners>? RegisterNodeTypes { get; init; }

    /// <summary>命令节点的进程执行边界，未给出时使用系统进程。命令工具使用自己的进程边界。</summary>
    public IProcessRunner? CommandNodeProcessRunner { get; init; }

    /// <summary>Llm 节点使用的执行运行器工厂，未给出时使用核心装配的工厂。</summary>
    public IExecutionRunnerFactory? LlmRunnerFactory { get; init; }

    /// <summary>其余内置节点使用的执行运行器工厂，未给出时按组合结果建立。</summary>
    public FlowNodeExecutionRunners? ExecutionRunners { get; init; }
}

/// <summary>图流程装配结果：流程库、流程目录、流程描述编译器、执行运行器与宿主开始输入，供同一宿主装配其他流程实现。</summary>
public sealed record GraphFlowComposition(
    FlowLibrary Library,
    GraphFlowCatalog Catalog,
    IFlowSemanticCompiler Compiler,
    FlowNodeExecutionRunners Runners,
    IHostStartInputs HostStartInputs);

/// <summary>图流程装配入口：注册流程库、节点类型、图流程实现与图记录编解码。</summary>
public static class GraphFlowServiceCollectionExtensions
{
    /// <summary>在核心装配之后并入图流程，返回流程库与描述编译器。</summary>
    public static ErrorOr<GraphFlowComposition> AddKuroeGraphFlowsComposition(
        this IServiceCollection services,
        KuroeComposition composition,
        GraphFlowOptions? options = null)
    {
        GraphFlowOptions graphOptions = options ?? new GraphFlowOptions();
        KuroePaths paths = composition.Paths;
        TimeProvider time = composition.Time;

        HostStartInputsStore hostInputsStore = new(paths.HostStartInputsFile, composition.Files);
        ErrorOr<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> hostForms = hostInputsStore.Load();
        if (hostForms.IsError)
        {
            return hostForms.ErrorsOrEmptyList;
        }

        ErrorOr<HostStartInputs> hostStartInputs = HostStartInputs.Create(hostForms.Value, StartSources.Supported);
        if (hostStartInputs.IsError)
        {
            return hostStartInputs.ErrorsOrEmptyList;
        }

        ErrorOr<TaskDirectory> taskDirectory = TaskDirectory.Create(paths.TasksDirectory, composition.Files);
        if (taskDirectory.IsError)
        {
            return taskDirectory.ErrorsOrEmptyList;
        }

        ToolContractCatalog contracts = new(composition.ToolDefinitions, composition.McpContracts);
        IProcessRunner process = graphOptions.CommandNodeProcessRunner ?? new ProcessRunner();
        IExecutionRunnerFactory llmRunner = graphOptions.LlmRunnerFactory ?? composition.LlmRunner;
        FlowNodeExecutionRunners runners = graphOptions.ExecutionRunners ?? new(
            llmRunner,
            new CommandExecutionRunnerFactory(process, time),
            new FileReadExecutionRunnerFactory(composition.Files),
            new FileWriteExecutionRunnerFactory(composition.Files),
            new InputExecutionRunnerFactory(composition.InputChannel, time),
            new ApprovalExecutionRunnerFactory(composition.InputChannel, time));
        ErrorOr<Success> presentations = ExecutionReportDecoders.Register(composition.ReportDecoders);
        if (presentations.IsError)
        {
            return presentations.ErrorsOrEmptyList;
        }

        NodeTypeDescriptionRegistry typeFiles = new();
        JsonNodeFormat nodeFormat = new();
        JsonFlowFormat flowFormat = new();
        IFlowExpander expander = new NodeLibraryExpander();
        IFlowSemanticsAnalyzer semantics = new FlowSemanticsAnalyzer();
        PortTypeRegistry portTypes = new();
        graphOptions.RegisterPortTypes?.Invoke(portTypes);
        FlowDescriptionCompiler descriptionCompiler = new(typeFiles, expander, semantics, portTypes);
        IFlowGraphCompiler graphCompiler = new FlowGraphCompiler(semantics);
        IFlowCompiler flowCompiler = new FlowCompilation(descriptionCompiler, graphCompiler);
        ContainerNodeTypeDescriptions.RegisterInto(typeFiles);
        LlmNodeTypeDescriptions.RegisterInto(typeFiles, contracts);
        FileNodeTypeDescriptions.RegisterInto(typeFiles, paths.WorkingDirectory);
        CommandNodeTypeDescriptions.RegisterInto(typeFiles, paths.WorkingDirectory);
        GraphNodeCapabilities capabilities = new();
        FlowNodeExecution.Register(capabilities, runners);
        if (composition.GitHubClient is { } gitHubClient)
        {
            GitHubNodeTypeDescriptions.RegisterInto(typeFiles, composition.GitHub?.GrantedPermissions);
            IExecutionRunnerFactory gitHubRunner = new GitHubExecutionRunnerFactory(gitHubClient, time);
            capabilities.Register(GitHubNodeTypes.Name, type => GitHubNodeExecution.Bind(type, gitHubRunner, composition.GitHub?.GrantedPermissions));
            ErrorOr<Success> gitHubDecoder = composition.ReportDecoders.Register(new GitHubExecutionReportDecoder());
            if (gitHubDecoder.IsError)
            {
                return gitHubDecoder.ErrorsOrEmptyList;
            }
        }

        if (composition.GitLabClient is { } gitLabClient)
        {
            GitLabNodeTypeDescriptions.RegisterInto(typeFiles, composition.GitLab?.GrantedPermissions);
            IExecutionRunnerFactory gitLabRunner = new GitLabExecutionRunnerFactory(gitLabClient, time);
            capabilities.Register(GitLabNodeTypes.Name, type => GitLabNodeExecution.Bind(type, gitLabRunner, composition.GitLab?.GrantedPermissions));
            ErrorOr<Success> gitLabDecoder = composition.ReportDecoders.Register(new GitLabExecutionReportDecoder());
            if (gitLabDecoder.IsError)
            {
                return gitLabDecoder.ErrorsOrEmptyList;
            }
        }

        if (composition.ForgejoClient is { } forgejoClient)
        {
            ForgejoNodeTypeDescriptions.RegisterInto(typeFiles, composition.Forgejo?.GrantedPermissions);
            IExecutionRunnerFactory forgejoRunner = new ForgejoExecutionRunnerFactory(forgejoClient, time);
            capabilities.Register(ForgejoNodeTypes.Name, type => ForgejoNodeExecution.Bind(type, forgejoRunner, composition.Forgejo?.GrantedPermissions));
            ErrorOr<Success> forgejoDecoder = composition.ReportDecoders.Register(new ForgejoExecutionReportDecoder());
            if (forgejoDecoder.IsError)
            {
                return forgejoDecoder.ErrorsOrEmptyList;
            }
        }

        if (composition.GiteaClient is { } giteaClient)
        {
            GiteaNodeTypeDescriptions.RegisterInto(typeFiles, composition.Gitea?.GrantedPermissions);
            IExecutionRunnerFactory giteaRunner = new GiteaExecutionRunnerFactory(giteaClient, time);
            capabilities.Register(GiteaNodeTypes.Name, type => GiteaNodeExecution.Bind(type, giteaRunner, composition.Gitea?.GrantedPermissions));
            ErrorOr<Success> giteaDecoder = composition.ReportDecoders.Register(new GiteaExecutionReportDecoder());
            if (giteaDecoder.IsError)
            {
                return giteaDecoder.ErrorsOrEmptyList;
            }
        }

        graphOptions.RegisterNodeTypes?.Invoke(typeFiles, capabilities, runners);

        ErrorOr<FlowLibrary> flows = FlowLibrary.Create(
            new FlowStore(
                paths.ConfigDirectory,
                paths.WorkingDirectory,
                nodeFormat,
                flowFormat,
                composition.Files),
            descriptionCompiler);
        if (flows.IsError)
        {
            return flows.ErrorsOrEmptyList;
        }
        GraphFlowCatalog catalog = new(flows.Value, flowCompiler);
        FlowSnapshotSource snapshots = new(flows.Value, nodeFormat, flowFormat);
        FlowSnapshotCompiler snapshotCompiler = new(nodeFormat, flowFormat, flowCompiler);
        services.AddSingleton(flows.Value);
        services.AddSingleton(catalog);
        services.AddSingleton<IFlowCatalog>(catalog);
        services.AddSingleton<IFlowLibrary>(flows.Value);
        services.AddSingleton<IFlowImplementationFailures>(catalog);
        services.AddSingleton<IFlowRuntimeCatalog>(catalog);
        services.AddSingleton<IFlowSnapshotSource>(snapshots);
        services.AddSingleton<IFlowSnapshotCompiler>(snapshotCompiler);
        services.AddSingleton<IHostStartInputsFile>(hostInputsStore);
        services.AddSingleton(hostStartInputs.Value);
        services.AddSingleton<IHostStartInputs>(hostStartInputs.Value);
        services.AddSingleton<IHostTaskStart>(sp => new KuroeTaskStart(
            paths.WorkingDirectory,
            taskDirectory.Value,
            () => sp.GetRequiredService<ModelService>().Current?.Value));
        services.AddSingleton(portTypes);
        services.AddSingleton<IPortTypeRegistry>(portTypes);
        services.AddSingleton(descriptionCompiler);
        services.AddSingleton<IFlowDescriptionCompiler>(descriptionCompiler);
        services.AddSingleton<IFlowSemanticCompiler>(descriptionCompiler);
        services.AddSingleton(semantics);
        services.AddSingleton(graphCompiler);
        services.AddSingleton<IFlowRecordCodec, GraphFlowRecordCodec>();
        services.AddSingleton<IExecutionNodeDeclarationResolver>(
            sp => new NodeModelResolver(sp.GetRequiredService<IModelAccess>()));
        GraphFlowTemplateSource templates = new(catalog, hostStartInputs.Value);
        composition.FlowTemplates.Register(templates);
        services.AddSingleton<IFlowTemplateSource>(templates);
        services.AddSingleton(sp => new FlowProvider(
            new GraphFlowIdentity(catalog),
            new GraphFlowSubmission(
                catalog,
                snapshotCompiler,
                hostStartInputs.Value,
                sp.GetRequiredService<IHostTaskStart>(),
                sp.GetRequiredService<IExecutionNodeDeclarationResolver>(),
                sp.GetRequiredService<ITaskExecutionGateway>(),
                capabilities,
                time,
                composition.PersistTasks ? snapshots : null),
            new GraphFlowStateBinder(),
            new GraphFlowControlFactory(
                sp.GetRequiredService<IExecutionNodeDeclarationResolver>(),
                sp.GetRequiredService<ITaskExecutionGateway>(),
                time),
            new GraphFlowPresentation(),
            new GraphFlowRecordSource()));

        return new GraphFlowComposition(
            flows.Value,
            catalog,
            descriptionCompiler,
            runners,
            hostStartInputs.Value);
    }

    /// <summary>在核心装配之后并入图流程。核心不引用图流程实现。</summary>
    public static ErrorOr<Success> AddKuroeGraphFlows(
        this IServiceCollection services,
        KuroeComposition composition,
        GraphFlowOptions? options = null)
    {
        ErrorOr<GraphFlowComposition> graph = services.AddKuroeGraphFlowsComposition(composition, options);
        if (graph.IsError)
        {
            return graph.ErrorsOrEmptyList;
        }

        return ExecutionReportDecoders.Verify(
            composition.ReportDecoders,
            composition.TemplateCatalog.All());
    }
}