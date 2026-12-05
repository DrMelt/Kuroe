using Kuroe.Host.Composition;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using System.Text.Json;
using ApiHub.Shared.Models;
using ErrorOr;
using Kuroe.Host.Composition.Catalogs;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.Files;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.Flow.Library;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;
using Kuroe.Kernel.Tasks.Persistence.Saving.Shared;
using Kuroe.Host.Ability.Runner.Llm.Tools;
using Kuroe.Host.Assistant;
using Kuroe.Flow.TestSupport;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Kernel.Tasks.Runtime;
using Kuroe.Host.Composition.Pending;
using Kuroe.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace Kuroe.Console.Tests.Support;

/// <summary>在内存文件访问上装配一套 Kuroe，用假执行器驱动流程。</summary>
public sealed class TestEnvironment : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly NotifiedTaskWaiter _waiter;

    private TestEnvironment(
        string root,
        InMemoryWorkspaceFiles files,
        ServiceProvider provider,
        FakeRunner runner,
        TaskLoadReport loaded)
    {
        Root = root;
        Files = files;
        _provider = provider;
        Loaded = loaded;
        Runner = runner;
        Registry = provider.GetRequiredService<TaskRegistry>();
        TaskReader = provider.GetRequiredService<ITaskReader>();
        Tasks = provider.GetRequiredService<TaskService>();
        Pendings = provider.GetRequiredService<PendingService>();
        _waiter = new NotifiedTaskWaiter(
            TaskReader,
            provider.GetRequiredService<ITaskChangeSource>());
    }

    /// <summary>工作目录根。</summary>
    public string Root { get; }

    /// <summary>内存文件访问，用例经它读写工作目录内的文件。</summary>
    public InMemoryWorkspaceFiles Files { get; }

    /// <summary>启动加载的报告，被其他实例占用的任务在这里列出。</summary>
    public TaskLoadReport Loaded { get; }

    public FakeRunner Runner { get; }

    public TaskRegistry Registry { get; }

    /// <summary>任务索引的只读快照面，用例读取任务状态时使用。</summary>
    public ITaskReader TaskReader { get; }

    public TaskService Tasks { get; }

    /// <summary>等待型节点的宿主功能，回答与批准经它交付外部输入。</summary>
    public PendingService Pendings { get; }

    /// <summary>存档协调，用例据此把待写状态显式落盘。</summary>
    public ITaskRecordCoordinator Records => _provider.GetRequiredService<ITaskRecordCoordinator>();

    /// <summary>内置助手会话宿主。</summary>
    public DialogueHost Dialogue => _provider.GetRequiredService<DialogueHost>();

    /// <summary>当前会话摘要，没有当前会话时抛异常。</summary>
    public DialogueSessionInfo Session =>
        Dialogue.Active ?? throw new InvalidOperationException("没有当前会话。");

    /// <summary>把一轮输入交给当前会话，没有会话时按当前配置新建。</summary>
    public async Task<ErrorOr<Success>> SayAsync(
        string input,
        Kernel.Execution.Shared.Journal.ProcessObserver? observer = null)
    {
        if (Dialogue.Active is not { } session)
        {
            ErrorOr<DialogueSessionInfo> created = Dialogue.Create();
            if (created.IsError)
            {
                return created.ErrorsOrEmptyList;
            }

            session = created.Value;
        }

        return await Dialogue.SendAsync(session.Id, input, observer);
    }

    public SettingsProvider Settings => _provider.GetRequiredService<SettingsProvider>();

    public FlowLibrary Flows => _provider.GetRequiredService<FlowLibrary>();

    /// <summary>流程库操作。</summary>
    public IFlowLibrary Library => _provider.GetRequiredService<IFlowLibrary>();

    /// <summary>流程模板目录。</summary>
    public IFlowTemplateCatalog Templates => _provider.GetRequiredService<IFlowTemplateCatalog>();

    /// <summary>宿主开始输入表，流程展示与任务提交共用。</summary>
    public IHostStartInputs HostStartInputs => _provider.GetRequiredService<IHostStartInputs>();

    public CatalogService Catalog => _provider.GetRequiredService<CatalogService>();

    public ModelService Models => _provider.GetRequiredService<ModelService>();

    public ToolCollection Tools => _provider.GetRequiredService<ToolCollection>();

    public IReadOnlyList<Host.Ability.Tool.Json.ConfiguredTool> ConfiguredTools =>
        _provider.GetRequiredService<IReadOnlyList<Host.Ability.Tool.Json.ConfiguredTool>>();

    /// <summary>测试默认写入的流程文件与宿主开始输入表，模型经宿主输入 MODEL 取当前选择，供按名提交的执行测试使用。</summary>
    private const string TestFlowFile = """
        {
          "HostStartInputs": { "默认": { "MODEL_NAME": "MODEL" } },
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Prompt": "把目标写成可实施的计划。" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ], "Nodes": [
                    { "Name": "分配执行", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Tools": ["GetLocalTime"] }, "Inputs": [{ "Name": "计划" }], "From": [ { "计划": "@计划" } ] }
                  ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>装配失败时返回错误，用于校验类断言。未给流程文件时写入测试自带流程，flowsJson 传空对象即空流程库。</summary>
    public static ErrorOr<TestEnvironment> TryCreate(string? flowsJson = null, bool seedCatalog = true) =>
        TryCreateAt(
            Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N")),
            flowsJson,
            seedCatalog,
            new InMemoryWorkspaceFiles(),
            new InMemoryTaskLeaseStores());

    /// <summary>在指定工作目录与共享的内存文件访问上装配，用于跨会话重载存档。</summary>
    public static ErrorOr<TestEnvironment> TryCreateAt(
        string root,
        string? flowsJson,
        bool seedCatalog,
        InMemoryWorkspaceFiles files,
        InMemoryTaskLeaseStores leases)
    {
        KuroePaths paths = KuroePaths.At(root);
        string? flowsText = flowsJson ?? TestFlowFile;
        if (flowsText is not null)
        {
            WriteFlowFiles(files, paths, flowsText);
        }

        var services = new ServiceCollection();
        services.AddLogging();
        var runner = new FakeRunner();

        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            paths,
            new KuroeCompositionOptions { Files = files, LeaseStores = leases.Create });
        if (composition.IsError)
        {
            return composition.ErrorsOrEmptyList;
        }

        ErrorOr<Success> graph = services.AddKuroeGraphFlows(
            composition.Value,
            new GraphFlowOptions
            {
                RegisterNodeTypes = NodeTypes.Register,
                LlmRunnerFactory = runner,
            });
        if (graph.IsError)
        {
            return graph.ErrorsOrEmptyList;
        }

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, Path.Combine(root, "source"));
        if (assistant.IsError)
        {
            return assistant.ErrorsOrEmptyList;
        }

        for (int index = services.Count - 1; index >= 0; index--)
        {
            if (services[index].ServiceType == typeof(IExecutionRunnerFactory))
            {
                services.RemoveAt(index);
            }
        }

        services.AddSingleton<IExecutionRunnerFactory>(runner);
        services.AddSingleton<ITaskIdSource>(new SequentialTaskIdSource());
        ServiceProvider provider = services.BuildServiceProvider();
        TaskLoadReport loaded = composition.Value.PersistTasks
            ? provider.GetRequiredService<ITaskRestoreService>()
                .Restore()
                .Merge(provider.GetRequiredService<DialogueHost>().Restore())
            : new TaskLoadReport([], [], []);

        if (seedCatalog)
        {
            CatalogService catalog = provider.GetRequiredService<CatalogService>();
            catalog.AddProvider("test", "https://example.invalid/v1", "key").ThrowIfError();
            catalog.AddModel(
                ModelName.Create("fake").Value,
                ProviderName.Create("test").Value,
                ProviderModelName.Create("fake").Value).ThrowIfError();
            provider.GetRequiredService<ModelService>().Select(ModelName.Create("fake").Value).ThrowIfError();
        }

        return new TestEnvironment(root, files, provider, runner, loaded);
    }

    public static TestEnvironment Create(string? flowsJson = null, bool seedCatalog = true) =>
        TryCreate(flowsJson, seedCatalog).ThrowIfError();

    /// <summary>在指定工作目录与共享的内存文件访问上装配，用于跨会话重载存档。</summary>
    public static TestEnvironment CreateAt(
        string root,
        string? flowsJson,
        bool seedCatalog,
        InMemoryWorkspaceFiles files,
        InMemoryTaskLeaseStores leases) =>
        TryCreateAt(root, flowsJson, seedCatalog, files, leases).ThrowIfError();

    /// <summary>把测试夹具按顶层字段写成节点库、流程与宿主开始输入表，空对象不写文件。</summary>
    private static void WriteFlowFiles(InMemoryWorkspaceFiles files, KuroePaths paths, string text)
    {
        text = LlmTestDefaults.ApplyJson(text);
        text = FlowTestDefaults.EnsureFromInputsJson(text);
        string nodesFile = Path.Combine(paths.ConfigDirectory, "library.node.json");
        string flowsFile = Path.Combine(paths.ConfigDirectory, "flows.flow.json");
        try
        {
            using JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
            JsonElement root = document.RootElement;
            bool written = false;
            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in root.EnumerateObject())
                {
                    if (string.Equals(property.Name, "Nodes", StringComparison.OrdinalIgnoreCase))
                    {
                        files.WriteTextAtomic(nodesFile, $"{{\"Nodes\":{property.Value.GetRawText()}}}");
                        written = true;
                    }
                    else if (string.Equals(property.Name, "Flows", StringComparison.OrdinalIgnoreCase))
                    {
                        files.WriteTextAtomic(flowsFile, $"{{\"Flows\":{property.Value.GetRawText()}}}");
                        written = true;
                    }
                    else if (string.Equals(property.Name, "HostStartInputs", StringComparison.OrdinalIgnoreCase))
                    {
                        files.WriteTextAtomic(paths.HostStartInputsFile, $"{{\"HostStartInputs\":{property.Value.GetRawText()}}}");
                        written = true;
                    }
                }
            }

            if (!written && text.Trim() is not "{}")
            {
                files.WriteTextAtomic(flowsFile, text);
            }
        }
        catch (JsonException)
        {
            files.WriteTextAtomic(flowsFile, text);
        }
    }

    /// <summary>按 目标 端口提交任务，未点名时用测试默认写入的那条流程。</summary>
    public TaskId Submit(string goal, FlowName? flow = null) =>
        Submit(StartInputs.Single(new PortName("目标"), goal), flow);

    /// <summary>按开始输入表提交任务，未点名时用测试默认写入的那条流程。</summary>
    public TaskId Submit(StartInputs inputs, FlowName? flow = null) =>
        Tasks.Submit(inputs, flow ?? new FlowName("默认"), null).ThrowIfError().Id;

    public TaskSnapshot Snapshot(TaskId id) => TaskReader.Find(id).ThrowIfError();

    /// <summary>等到任务满足条件为止。</summary>
    public TaskSnapshot Wait(TaskId id, TaskPredicate condition) => _waiter.Wait(id, condition);

    /// <summary>等任务不再自动推进：已完成、阻塞、终止或暂停，且没有在跑执行。停在等待节点不构成收口。</summary>
    public TaskSnapshot Settle(TaskId id) => _waiter.Settle(id);

    /// <summary>任务里是否有停在等待的节点。</summary>
    public bool Awaiting(TaskId id) =>
        Pendings.Pending(id) is { IsError: false } pending && pending.Value.Count > 0;

    /// <summary>任务里停在给定等待种类的节点路径。</summary>
    public IReadOnlyList<NodePath> Awaiting(TaskId id, PendingKind kind) =>
        Pendings.Pending(id) is { IsError: false } pending
            ? [.. pending.Value.Where(node => node.Kind == kind).Select(node => NodeStepPaths.ToNodePath(node.Step))]
            : [];

    public void Dispose()
    {
        _waiter.Dispose();
        Tasks.ShutdownAsync().GetAwaiter().GetResult();
        _provider.Dispose();
    }
}

public static class ErrorOrExtensions
{
    /// <summary>出错时把全部错误说明拼进异常信息。</summary>
    public static T ThrowIfError<T>(this ErrorOr<T> result) =>
        result.IsError
            ? throw new InvalidOperationException(string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)))
            : result.Value;

    public static void ThrowIfError(this ErrorOr<Success> result)
    {
        if (result.IsError)
        {
            throw new InvalidOperationException(string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));
        }
    }
}
