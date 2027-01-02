using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using ApiHub.Contract.Models;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Assistant;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Pending;
using Kuroe.Host.FlowIntegration.Flow;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract;
using Kuroe.Kernel.TaskModel.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kuroe.Application;

/// <summary>一次代码接口会话的装配与释放。装配顺序是核心、流程实现、助手，任一步失败即停下。
/// 各能力端口只在这里接线，宿主、展示层与网络层都只经代码接口使用。</summary>
internal sealed class KuroeSession : IKuroeSession
{
    private readonly ServiceProvider _provider;
    private readonly ITaskControl _tasks;
    private readonly DialogueHost _dialogue;
    private readonly ITaskRestoreService _restore;
    private readonly TaskRegistry _registry;
    private readonly Kernel.TaskModel.Presentation.Contract.ITaskChangeSource _taskChanges;
    private readonly SnapshotMapper _mapper;
    private readonly TimeProvider _time;
    private readonly Action<Kernel.Execution.Contract.Notice.ExecutionNotice> _onNotified;
    private readonly Action<DialogueTurnNotice> _onTurnCompleted;
    private Action<Kernel.TaskModel.Contract.TaskId>? _onTaskChanged;
    private Action<ExecutionNotice>? _notified;
    private int _disposed;

    private KuroeSession(ServiceProvider provider)
    {
        _provider = provider;
        _tasks = provider.GetRequiredService<ITaskControl>();
        _dialogue = provider.GetRequiredService<DialogueHost>();
        _restore = provider.GetRequiredService<ITaskRestoreService>();
        _registry = provider.GetRequiredService<TaskRegistry>();
        _taskChanges = provider.GetRequiredService<Kernel.TaskModel.Presentation.Contract.ITaskChangeSource>();
        CatalogService catalog = provider.GetRequiredService<CatalogService>();
        ModelService models = provider.GetRequiredService<ModelService>();
        IFlowTemplateCatalog templates = provider.GetRequiredService<IFlowTemplateCatalog>();
        ToolSet tools = provider.GetRequiredService<ToolSet>();
        _time = provider.GetRequiredService<TimeProvider>();
        _mapper = new SnapshotMapper(provider.GetRequiredService<ExecutionReportDecoderCatalog>());
        Summary = StartupSummaryOf(catalog, models, templates, tools);
        Delivery = new ApplicationPendingDelivery(provider.GetRequiredService<PendingService>());
        Actions = new ApplicationTaskActions(_tasks, _mapper);
        Flows = new ApplicationFlowTemplates(templates);
        Library = new ApplicationFlowLibrary(provider.GetRequiredService<IFlowLibrary>());
        Assistant = new ApplicationAssistantSessions(_dialogue);
        Catalog = new ApplicationCatalogPort(catalog, models);
        Settings = new ApplicationSettingsPort(provider.GetRequiredService<SettingsProvider>());
        Tools = new ApplicationToolCatalog(
            tools,
            provider.GetRequiredService<IReadOnlyList<ConfiguredTool>>(),
            provider.GetRequiredService<IReadOnlyList<McpServerDefinition>>());
        Tasks = new ApplicationTaskReader(
            provider.GetRequiredService<Kernel.TaskModel.Presentation.Contract.ITaskReader>(),
            _mapper);
        _onNotified = notice =>
            _notified?.Invoke(new ExecutionNotice(ViewStates.Of(notice.Level), notice.Text));
        _onTurnCompleted = notice =>
            TurnCompleted?.Invoke(new DialogueTurnArrival(
                SnapshotMapper.TaskId(notice.Session),
                notice.Errors));
        _registry.Notified += _onNotified;
        _dialogue.TurnCompleted += _onTurnCompleted;
    }

    /// <inheritdoc/>
    public IPendingDelivery Delivery { get; }

    /// <inheritdoc/>
    public ITaskActionPort Actions { get; }

    /// <inheritdoc/>
    public IFlowTemplates Flows { get; }

    /// <inheritdoc/>
    public IFlowLibraryPort Library { get; }

    /// <inheritdoc/>
    public IAssistantSessions Assistant { get; }

    /// <inheritdoc/>
    public ICatalogPort Catalog { get; }

    /// <inheritdoc/>
    public ISettingsPort Settings { get; }

    /// <inheritdoc/>
    public IToolCatalog Tools { get; }

    /// <inheritdoc/>
    public ITaskReader Tasks { get; }

    /// <inheritdoc/>
    public StartupSummary Summary { get; }

    /// <inheritdoc/>
    public DateTimeOffset Now => _time.GetUtcNow();

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? Notified
    {
        add => _notified += value;
        remove => _notified -= value;
    }

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted;

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged;

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged
    {
        add => Assistant.StreamChanged += value;
        remove => Assistant.StreamChanged -= value;
    }

    /// <inheritdoc/>
    public Contract.TaskLoadReport Restore()
    {
        Kernel.TaskModel.Persistence.Restoring.Contract.TaskLoadReport merged = _restore.Restore().Merge(_dialogue.Restore());

        return new Contract.TaskLoadReport(
            [.. merged.Loaded.Select(task => SnapshotMapper.TaskId(task.Id))],
            [.. merged.Busy.Select(SnapshotMapper.TaskId)],
            [.. merged.Failures.Select(failure => new Contract.TaskLoadFailure(
                failure.Task is { } task ? SnapshotMapper.TaskId(task) : null,
                failure.Source,
                failure.Errors))]);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _registry.Notified -= _onNotified;
        _dialogue.TurnCompleted -= _onTurnCompleted;
        (Assistant as IDisposable)?.Dispose();
        if (_onTaskChanged is { } onTaskChanged)
        {
            _taskChanges.Changed -= onTaskChanged;
        }
        try
        {
            await _tasks.ShutdownAsync().ConfigureAwait(false);
        }
        finally
        {
            try
            {
                await _dialogue.CloseAsync().ConfigureAwait(false);
            }
            finally
            {
                await _provider.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private void SubscribeTaskChanges()
    {
        _onTaskChanged = task => TaskChanged?.Invoke(SnapshotMapper.TaskId(task));
        _taskChanges.Changed += _onTaskChanged;
    }

    private static StartupSummary StartupSummaryOf(
        CatalogService catalog,
        ModelService models,
        IFlowTemplateCatalog flows,
        ToolSet tools)
    {
        CatalogContents contents = catalog.Snapshot();
        int flowCount = flows.All().Select(flow => flow.Name).Distinct(StringComparer.Ordinal).Count();

        return new StartupSummary(
            models.Current?.Value,
            contents.Providers.Length,
            contents.Models.Length,
            flowCount,
            tools.Names.Count);
    }

    /// <summary>按工作目录装配核心、流程实现与助手并构建容器。日志级别取核心装配的启动配置。</summary>
    /// <param name="paths">工作目录路径布局。</param>
    /// <param name="sourceDirectory">随程序导出的源码与文档目录，交给助手工具。</param>
    /// <param name="options">装配选项，测试用内存文件访问与内存租约替换文件系统。</param>
    /// <param name="configure">构建容器前的追加注册，供测试替换运行器。</param>
    internal static KuroeSessionStartup Assemble(
        KuroeWorkspaceLayout paths,
        string sourceDirectory,
        ApplicationAssemblyOptions? options = null,
        Action<IServiceCollection>? configure = null)
    {
        ApplicationAssemblyOptions used = options ?? new ApplicationAssemblyOptions();
        KuroePaths corePaths = KuroePaths.At(paths.WorkingDirectory);
        var services = new ServiceCollection();
        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            corePaths,
            new KuroeCompositionOptions
            {
                Files = used.Files,
                LeaseStores = used.LeaseStores,
                Time = used.Time,
            });
        if (composition.IsError)
        {
            return new KuroeSessionStartup.Rejected([], composition.ErrorsOrEmptyList);
        }

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(
            composition.Value,
            new GraphFlowOptions { RegisterNodeTypes = ApplicationNodeTypes.Register });
        if (flows.IsError)
        {
            return new KuroeSessionStartup.Rejected([], flows.ErrorsOrEmptyList);
        }

        FlowIntegrationResult flowResult = flows.Value;
        if (flowResult.Unavailable.Count > 0)
        {
            return new KuroeSessionStartup.Rejected(flowResult.Warnings, flowResult.Unavailable);
        }

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, sourceDirectory);
        if (assistant.IsError)
        {
            return new KuroeSessionStartup.Rejected(flowResult.Warnings, assistant.ErrorsOrEmptyList);
        }

        configure?.Invoke(services);
        services.AddLogging(builder => builder.SetMinimumLevel(composition.Value.Startup.LogLevel));

        ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        try
        {
            KuroeSession session = new(provider);
            session.SubscribeTaskChanges();
            return new KuroeSessionStartup.Started(flowResult.Warnings, session);
        }
        catch
        {
            provider.Dispose();

            throw;
        }
    }
}

/// <summary>代码接口的装配选项。文件访问、租约与时钟可由测试替换为内存实现。</summary>
internal sealed record ApplicationAssemblyOptions
{
    /// <summary>文件访问实现，未给出时使用系统文件访问。</summary>
    public FileSystem.Contract.IWorkspaceFiles? Files { get; init; }

    /// <summary>按存档目录建立任务租约的工厂，未给出时使用文件租约。</summary>
    public Func<string, Kernel.TaskModel.Persistence.FileSystem.Contract.ITaskLeaseStore>? LeaseStores { get; init; }

    /// <summary>打时间戳用的时钟，未给出时使用系统时钟。</summary>
    public TimeProvider? Time { get; init; }
}

/// <summary>代码接口首次接入时的默认装配入口。</summary>
public static class KuroeSessionHost
{
    /// <summary>把代码接口会话装配的公开入口接到调用方。</summary>
    public static KuroeSessionStartup Start(
        KuroeWorkspaceLayout paths,
        string sourceDirectory,
        Action<IServiceCollection>? configure = null) =>
        KuroeSession.Assemble(paths, sourceDirectory, null, configure);
}

/// <summary>代码接口追加的等待型节点类型：输入与审批的描述以及图能力。</summary>
internal static class ApplicationNodeTypes
{
    /// <summary>把内置的输入与审批节点类型注册进描述注册表与图能力。</summary>
    public static void Register(
        FlowDescription.Compilation.Contract.NodeType.INodeTypeDescriptionRegistry types,
        Flow.Graph.Contract.RuntimeGraph.Execution.GraphNodeCapabilities capabilities,
        Host.FlowIntegration.GraphFlow.NodeExecution.FlowNodeExecutionRunners runners)
    {
        Host.Ability.Node.Input.InputNodeTypeDescriptions.RegisterInto(types);
        Host.Ability.Node.Approval.ApprovalNodeTypeDescriptions.RegisterInto(types);
        Host.FlowIntegration.GraphFlow.NodeExecution.FlowNodeExecution.RegisterInteractive(capabilities, runners);
    }
}
