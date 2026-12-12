using ErrorOr;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Flow.Library;
using Kuroe.Host.Assistant;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Ability.Runner.Llm.Tools;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.Catalogs;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.Files;
using Kuroe.Host.Composition.Pending;
using Kuroe.Host.FlowIntegration.Flows;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Shared.Notice;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Runtime;
using Kuroe.Kernel.Tasks.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kuroe.Console;

/// <summary>一次全屏终端的服务装配与释放。装配顺序是核心、流程实现、助手，任一步失败即停下。
/// 五类端口只在这里接线，页面、路由与内容来源都只经接口使用。</summary>
internal sealed class TuiSession : ITuiSession
{
    private readonly ServiceProvider _provider;
    private readonly ITaskControl _tasks;
    private readonly DialogueHost _dialogue;
    private readonly ITaskRestoreService _restore;
    private readonly TuiShutdown _shutdown;
    private readonly TaskRegistry _registry;
    private readonly ITaskChangeSource _taskChanges;

    private TuiSession(ServiceProvider provider)
    {
        _provider = provider;
        _tasks = provider.GetRequiredService<ITaskControl>();
        _dialogue = provider.GetRequiredService<DialogueHost>();
        _restore = provider.GetRequiredService<ITaskRestoreService>();
        _registry = provider.GetRequiredService<TaskRegistry>();
        _taskChanges = provider.GetRequiredService<ITaskChangeSource>();
        IFlowTemplateCatalog templates = provider.GetRequiredService<IFlowTemplateCatalog>();
        TimeProvider time = provider.GetRequiredService<TimeProvider>();
        StartupSummary summary = new TuiStartupSummary(
            provider.GetRequiredService<CatalogService>(),
            provider.GetRequiredService<ModelService>(),
            templates,
            provider.GetRequiredService<ToolCollection>()).Read();
        Delivery = new TuiPendingDelivery(provider.GetRequiredService<PendingService>());
        Actions = new TuiTaskActions(_tasks);
        Flows = new TuiFlowTemplates(templates);
        Library = new TuiFlowLibrary(provider.GetRequiredService<IFlowLibrary>());
        Assistant = new TuiAssistantSessions(_dialogue);
        Catalog = new TuiCatalogPort(
            provider.GetRequiredService<CatalogService>(),
            provider.GetRequiredService<ModelService>());
        Settings = new TuiSettingsPort(provider.GetRequiredService<SettingsProvider>());
        Content = new TuiPageContent(
            provider.GetRequiredService<ITaskReader>(),
            summary,
            time,
            Assistant,
            Flows,
            Library,
            new TuiToolCatalog(
                provider.GetRequiredService<ToolCollection>(),
                provider.GetRequiredService<IReadOnlyList<ConfiguredTool>>()),
            Catalog,
            Settings,
            provider.GetRequiredService<ExecutionPresentationCatalog>(),
            provider.GetRequiredService<ProcessRecordPresentationCatalog>(),
            provider.GetRequiredService<PageShapeRegistry>());
        Summary = summary;
        _dialogue.TurnCompleted += notice =>
            TurnCompleted?.Invoke(new DialogueTurnArrival(notice.Session, notice.Errors));
        _shutdown = new TuiShutdown(
            () => _tasks.ShutdownAsync(),
            () => _dialogue.CloseAsync(),
            () => _provider.DisposeAsync());
    }

    /// <inheritdoc/>
    public IPageContent Content { get; }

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
    public StartupSummary Summary { get; }

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? Notified
    {
        add => _registry.Notified += value;
        remove => _registry.Notified -= value;
    }

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted;

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged
    {
        add => _taskChanges.Changed += value;
        remove => _taskChanges.Changed -= value;
    }

    /// <inheritdoc/>
    public event Action<ProcessRecordChange>? RecordChanged
    {
        add
        {
            _registry.RecordChanged += value;
            Assistant.RecordChanged += value;
        }
        remove
        {
            _registry.RecordChanged -= value;
            Assistant.RecordChanged -= value;
        }
    }

    /// <summary>取任务域与对话域两份恢复报告并合并。</summary>
    public TaskLoadReport Restore() => _restore.Restore().Merge(_dialogue.Restore());

    /// <summary>按任务关停、对话关闭、容器释放的顺序收口。</summary>
    public ValueTask DisposeAsync() => _shutdown.DisposeAsync();

    /// <summary>按工作目录装配核心、流程实现与助手并构建容器。日志级别取核心装配的启动配置，运行期不接控制台提供程序。</summary>
    /// <param name="paths">已解析的工作目录与配置路径。</param>
    /// <param name="sourceDirectory">随程序导出的源码与文档目录，交给助手工具。</param>
    /// <param name="options">装配选项，测试用内存文件访问与内存租约替换文件系统。</param>
    /// <param name="configure">构建容器前的追加注册，供测试替换运行器。</param>
    public static TuiStartup Assemble(
        KuroePaths paths,
        string sourceDirectory,
        TuiAssemblyOptions options,
        Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            paths,
            new KuroeCompositionOptions
            {
                Files = options.Files,
                LeaseStores = options.LeaseStores,
                Time = options.Time,
            });
        if (composition.IsError)
        {
            return new TuiStartup.Rejected([], composition.ErrorsOrEmptyList);
        }

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(
            composition.Value,
            new GraphFlowOptions { RegisterNodeTypes = TuiNodeTypes.Register });
        if (flows.IsError)
        {
            return new TuiStartup.Rejected([], flows.ErrorsOrEmptyList);
        }

        // 告警逐条写出但不阻断；没有可用实现的流程在装配助手之前停下
        FlowIntegrationResult flowResult = flows.Value;
        if (flowResult.Unavailable.Count > 0)
        {
            return new TuiStartup.Rejected(flowResult.Warnings, flowResult.Unavailable);
        }

        // 流程装配之后按全部流程模板的页面形态校验注册表，缺形态即拒绝启动
        ErrorOr<PageShapeRegistry> shapes = PageShapeRegistry.WithBuiltInShapes();
        if (shapes.IsError)
        {
            return new TuiStartup.Rejected(flowResult.Warnings, shapes.ErrorsOrEmptyList);
        }

        ErrorOr<Success> verified = shapes.Value.Verify(
            composition.Value.TemplateCatalog.All().Select(template => template.Page));
        if (verified.IsError)
        {
            return new TuiStartup.Rejected(flowResult.Warnings, verified.ErrorsOrEmptyList);
        }

        services.AddSingleton(shapes.Value);

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, sourceDirectory);
        if (assistant.IsError)
        {
            return new TuiStartup.Rejected(flowResult.Warnings, assistant.ErrorsOrEmptyList);
        }

        configure?.Invoke(services);

        // 全屏界面独占终端，运行期日志不接控制台提供程序，避免与界面争用
        services.AddLogging(builder => builder.SetMinimumLevel(composition.Value.Startup.LogLevel));

        ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        try
        {
            return new TuiStartup.Started(flowResult.Warnings, new TuiSession(provider));
        }
        catch
        {
            provider.Dispose();

            throw;
        }
    }
}
