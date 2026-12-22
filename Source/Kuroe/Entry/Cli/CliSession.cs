using ErrorOr;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.Host.FlowIntegration.Flow;
using Kuroe.Host.FlowIntegration.Example;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.Execution.Contract.Report;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Kuroe.Cli;

/// <summary>一次 CLI 调用的服务装配与释放。装配核心服务，任务写存档并占用租约，不加载存档，日志全部导向 stderr。</summary>
internal sealed class CliSession : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IReadOnlyList<IFlowImplementationFailures> _failuresSources;

    private CliSession(ServiceProvider provider)
    {
        _provider = provider;
        Registry = provider.GetRequiredService<TaskRegistry>();
        Tasks = provider.GetRequiredService<ITaskControl>();
        Library = provider.GetRequiredService<IFlowLibrary>();
        _failuresSources = [.. provider.GetServices<IFlowImplementationFailures>()];
        Templates = provider.GetRequiredService<IFlowTemplateCatalog>();
        Catalog = provider.GetRequiredService<CatalogService>();
        Models = provider.GetRequiredService<ModelService>();
        Settings = provider.GetRequiredService<SettingsProvider>();
        Examples = provider.GetRequiredService<IFlowExamples>();
        ReportDecoders = provider.GetRequiredService<ExecutionReportDecoderCatalog>();
    }

    /// <summary>用户任务域。</summary>
    public TaskRegistry Registry { get; }

    /// <summary>用户任务的提交与生命周期动作。</summary>
    public ITaskControl Tasks { get; }

    /// <summary>流程库操作。</summary>
    public IFlowLibrary Library { get; }

    /// <summary>流程实现的目标编译不可用流程。</summary>
    public IReadOnlyList<FlowFailure> Failures =>
        [.. _failuresSources.SelectMany(source => source.Failures)];

    /// <summary>流程实现的文档级编译错误。</summary>
    public IReadOnlyList<Error> DocumentErrors =>
        [.. _failuresSources.SelectMany(source => source.DocumentErrors)];

    /// <summary>流程模板目录。</summary>
    public IFlowTemplateCatalog Templates { get; }

    /// <summary>提供商与模型目录。</summary>
    public CatalogService Catalog { get; }

    /// <summary>当前模型的选择。</summary>
    public ModelService Models { get; }

    /// <summary>偏好配置。</summary>
    public SettingsProvider Settings { get; }

    /// <summary>内置流程示例。</summary>
    public IFlowExamples Examples { get; }

    /// <summary>执行报告解码目录，命令行据执行器身份取摘要。</summary>
    public ExecutionReportDecoderCatalog ReportDecoders { get; }

    /// <summary>装配一次调用的服务。工作目录为空时用进程当前目录，装配失败时返回全部启动错误。</summary>
    public static ErrorOr<CliSession> Create(
        string? workDirectory,
        Action<IServiceCollection>? configure = null,
        GraphFlowOptions? graphOptions = null,
        KuroeCompositionOptions? compositionOptions = null)
    {
        ErrorOr<KuroePaths> paths = KuroePaths.Resolve(workDirectory);
        if (paths.IsError)
        {
            return paths.ErrorsOrEmptyList;
        }

        var services = new ServiceCollection();
        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            paths.Value,
            (compositionOptions ?? new KuroeCompositionOptions()) with { PersistTasks = true });
        if (composition.IsError)
        {
            return composition.ErrorsOrEmptyList;
        }

        ErrorOr<FlowIntegrationResult> flows = services.AddKuroeFlowImplementations(
            composition.Value,
            graphOptions);
        if (flows.IsError)
        {
            return flows.ErrorsOrEmptyList;
        }

        ErrorOr<Success> examples = services.AddKuroeFlowExamples(composition.Value);
        if (examples.IsError)
        {
            return examples.ErrorsOrEmptyList;
        }

        configure?.Invoke(services);

        services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        services.AddLogging(builder => builder
            .SetMinimumLevel(composition.Value.Startup.LogLevel)
            .AddSimpleConsole(options =>
            {
                options.SingleLine = true;
                options.TimestampFormat = "HH:mm:ss ";
                options.ColorBehavior = LoggerColorBehavior.Disabled;
            }));

        ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        return new CliSession(provider);
    }

    /// <summary>中断全部任务并等待收口，随后释放容器。</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await Tasks.ShutdownAsync().ConfigureAwait(false);
        }
        finally
        {
            await _provider.DisposeAsync().ConfigureAwait(false);
        }
    }
}