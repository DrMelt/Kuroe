using System.Text.Json;
using ApiHub.Shared.Models;
using ErrorOr;
using Kuroe.Flow.Control.Runtime;
using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Flow.TestSupport;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Host.Ability.Node.Approval;
using Kuroe.Host.Ability.Node.Input;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Implementation.ContractTool;
using Kuroe.Host.Assistant;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Pending;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Saving.Contract;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.TaskModel.Contract;
using Microsoft.Extensions.DependencyInjection;
using Process;
using Xunit;

namespace Kuroe.Integration.Tests.Support;

/// <summary>在固定根路径的内存工作区里装配一套 Kuroe，用假执行器驱动流程。
/// 文件存取与任务租约都走内存替身，不落真实磁盘。</summary>
public sealed class TestEnvironment : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly ContractToolSource _contractTools;
    private readonly NotifiedTaskWaiter _waiter;

    private TestEnvironment(
        string root,
        InMemoryWorkspaceFiles files,
        InMemoryTaskLeaseStores leases,
        ServiceProvider provider,
        FakeRunner runner)
    {
        Root = root;
        Files = files;
        Leases = leases;
        _provider = provider;
        Runner = runner;
        Registry = provider.GetRequiredService<TaskRegistry>();
        TaskReader = provider.GetRequiredService<ITaskReader>();
        Executions = provider.GetRequiredService<ExecutionIndex>();
        runner.Executions = Executions;
        Tasks = provider.GetRequiredService<TaskService>();
        Pendings = provider.GetRequiredService<PendingService>();
        _waiter = new NotifiedTaskWaiter(
            TaskReader,
            provider.GetRequiredService<ITaskChangeSource>());
        _contractTools = new ContractToolSource();
        runner.ContractToolFactory = requests =>
            CreateContractTools(GraphExecution(requests.Id), requests);
    }

    /// <summary>工作目录根，固定路径，不落真实磁盘。</summary>
    public string Root { get; }

    /// <summary>内存文件访问，用例经它读写工作目录内的文件。</summary>
    public InMemoryWorkspaceFiles Files { get; }

    /// <summary>内存任务租约，用例经它探测租约占用。</summary>
    public InMemoryTaskLeaseStores Leases { get; }

    public FakeRunner Runner { get; }

    public TaskRegistry Registry { get; }

    /// <summary>任务索引的只读快照面，信息查询工具使用。</summary>
    public ITaskReader TaskReader { get; }

    /// <summary>全部任务域共享的执行索引。</summary>
    public ExecutionIndex Executions { get; }

    public TaskService Tasks { get; }

    /// <summary>流程运行期，转发任务命令到活跃控制实例。</summary>
    public IFlowRuntime Driver => _provider.GetRequiredService<IFlowRuntime>();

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
    public async Task<ErrorOr<Success>> SayAsync(string input, Action<ProcessRecordChange>? observer = null)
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

        void record(ProcessRecordChange change)
        {
            if (change.Task == session.Id)
            {
                observer?.Invoke(change);
            }
        }

        if (observer is not null)
        {
            Dialogue.RecordChanged += record;
        }

        try
        {
            return await Dialogue.SendAsync(session.Id, input);
        }
        finally
        {
            if (observer is not null)
            {
                Dialogue.RecordChanged -= record;
            }
        }
    }

    public SettingsProvider Settings => _provider.GetRequiredService<SettingsProvider>();

    public FlowLibrary Flows => _provider.GetRequiredService<FlowLibrary>();

    /// <summary>流程库只读查询。</summary>
    public GraphFlowCatalog FlowCatalog => _provider.GetRequiredService<GraphFlowCatalog>();

    /// <summary>流程模板目录。</summary>
    public IFlowTemplateCatalog Templates => _provider.GetRequiredService<IFlowTemplateCatalog>();

    /// <summary>执行表现目录，按执行器身份取表现段。</summary>
    public ExecutionPresentationCatalog Presentations =>
        _provider.GetRequiredService<ExecutionPresentationCatalog>();

    /// <summary>宿主开始输入表，流程展示与任务提交共用。</summary>
    public IHostStartInputs HostStartInputs => _provider.GetRequiredService<IHostStartInputs>();

    /// <summary>交回端口产出的契约函数，按执行创建。</summary>
    public ToolFunction PortToolFor(ExecutionId execution) => ContractTool(execution, ContractToolPaths.Port);

    /// <summary>上报无法完成的契约函数，按执行创建。</summary>
    public ToolFunction CannotCompleteToolFor(ExecutionId execution) => ContractTool(execution, ContractToolPaths.CannotComplete);

    /// <summary>撤回无法完成的契约函数，按执行创建。</summary>
    public ToolFunction WithdrawCannotCompleteToolFor(ExecutionId execution) =>
        ContractTool(execution, ContractToolPaths.WithdrawCannotComplete);

    /// <summary>查看执行契约状态的契约函数，按执行创建。</summary>
    public ToolFunction StatusToolFor(ExecutionId execution) => ContractTool(execution, ContractToolPaths.Status);

    /// <summary>按执行创建全部契约函数。</summary>
    public IReadOnlyList<ToolFunction> CreateContractTools(
        GraphExecution execution,
        IExecutionRequestEntry requests) =>
        _contractTools.Create(new ToolContext(
            new ExecutionPortAccess(requests.Request),
            new Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>>(),
            requests,
            execution.Input.ExecutionCount,
            execution.Input.MaxAttempts,
            [
                new ToolPath(ContractToolPaths.Port),
                new ToolPath(ContractToolPaths.CannotComplete),
                new ToolPath(ContractToolPaths.WithdrawCannotComplete),
                new ToolPath(ContractToolPaths.Status),
            ]));

    /// <summary>取指定路径的契约函数。</summary>
    private ToolFunction ContractTool(ExecutionId execution, string path)
    {
        GraphExecution found = GraphExecution(new ExecutionId(execution.Value));
        IReadOnlyList<ToolFunction> functions = CreateContractTools(found, Runner.EntryFor(execution));

        return functions.Single(function => function.Definition.Path.Value == path);
    }

    /// <summary>按中性执行号取图侧执行对象。</summary>
    public GraphExecution GraphExecution(ExecutionId id)
    {
        var (_, Owner) = Executions.FindOwned(id).ThrowIfError();
        IGraphFlowState state = (IGraphFlowState)Owner.FlowState;

        return state.Executions.Single(execution => execution.Id.Value == id.Value);
    }

    /// <summary>按步骤顺位取图侧执行快照。</summary>
    public IReadOnlyList<GraphExecutionSnapshot> GraphExecutions(TaskSnapshot task, int step) =>
        [.. task.View.Steps[step].Executions.Select(execution => GraphSnapshot(execution.Id))];

    /// <summary>按步骤标签取图侧执行快照。</summary>
    public IReadOnlyList<GraphExecutionSnapshot> GraphExecutions(TaskSnapshot task, string label) =>
        [.. task.View.Steps.Single(step => step.Label == label).Executions.Select(execution => GraphSnapshot(execution.Id))];

    private GraphExecutionSnapshot GraphSnapshot(int execution) =>
        GraphExecution(new ExecutionId(execution)).Snapshot();

    public CatalogService Catalog => _provider.GetRequiredService<CatalogService>();

    public ModelService Models => _provider.GetRequiredService<ModelService>();

    public IReadOnlyList<Host.Ability.Tool.Json.ConfiguredTool> ConfiguredTools =>
        _provider.GetRequiredService<IReadOnlyList<Host.Ability.Tool.Json.ConfiguredTool>>();

    /// <summary>工作目录下的路径。</summary>
    public string PathOf(params string[] segments) => Path.Combine([Root, .. segments]);

    /// <summary>在内存工作区写入一个文本文件，父目录一并建立。</summary>
    public void WriteFile(string path, string text) => Files.AddFile(path, text);

    /// <summary>读出内存工作区里一个文本文件的原文。</summary>
    public string ReadFile(string path) => Files.ReadText(path);

    /// <summary>内存工作区里是否存在该文件。</summary>
    public bool FileExists(string path) => Files.FileExists(path);

    /// <summary>内存工作区里是否存在该目录。</summary>
    public bool DirectoryExists(string path) => Files.DirectoryExists(path);

    /// <summary>任务目录的根。</summary>
    public string TasksDirectory => KuroePaths.At(Root).TasksDirectory;

    /// <summary>内存工作区里给定目录的直接子目录名字，按序数排序。</summary>
    public IReadOnlyList<string> Subdirectories(string directory) =>
        [.. Files.Directories(directory)
            .Select(path => Path.GetFileName(path))
            .Order(StringComparer.Ordinal)];

    /// <summary>内存工作区里给定目录的直接文件名字，按序数排序。</summary>
    public IReadOnlyList<string> FileNames(string directory) =>
        [.. Files.Files(directory)
            .Select(path => Path.GetFileName(path))
            .Order(StringComparer.Ordinal)];

    /// <summary>测试默认写入的流程文件与宿主开始输入表，模型经宿主输入 MODEL 取当前选择，供按名提交的执行测试使用。</summary>
    private const string TestFlowFile = """
        {
          "HostStartInputs": { "默认": { "MODEL_NAME": "MODEL" } },
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                "From": [ { "目标": "@目标" } ],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Inputs": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Prompt": "把目标写成可实施的计划。" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ], "Nodes": [
                    { "Name": "分配执行", "Kind": "Llm", "Inputs": [{ "Name": "计划", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Tools": ["GetLocalTime"] }, "From": [ { "计划": "@计划" } ] }
                  ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>图流程选项：其余内置节点使用真实运行器，Llm 走替身执行器。命令节点仍走进程边界。</summary>
    private static GraphFlowOptions CreateGraphOptions(
        IProcessRunner? process,
        IExecutionRunnerFactory runner,
        FlowNodeExecutionRunners? executionRunners) => new()
        {
            RegisterNodeTypes = (types, capabilities, runners) =>
            {
                InputNodeTypeDescriptions.RegisterInto(types);
                ApprovalNodeTypeDescriptions.RegisterInto(types);
                FlowNodeExecution.RegisterInteractive(capabilities, runners.Input, runners.Approval);
            },
            CommandNodeProcessRunner = process,
            LlmRunnerFactory = runner,
            ExecutionRunners = executionRunners,
        };

    /// <summary>命令、文件与等待型节点改用真实运行器，Llm 节点仍用替身执行器。用于验证各执行器写出的报告。</summary>
    private static FlowNodeExecutionRunners RealRunners(
        KuroeComposition composition,
        FakeRunner llm,
        IProcessRunner process,
        TimeProvider time) => new(
        llm,
        new CommandExecutionRunnerFactory(process, time),
        new FileReadExecutionRunnerFactory(composition.Files),
        new FileWriteExecutionRunnerFactory(composition.Files),
        new InputExecutionRunnerFactory(composition.InputChannel, time),
        new ApprovalExecutionRunnerFactory(composition.InputChannel, time));

    /// <summary>装配失败时返回错误，用于校验类断言。未给流程文件时写入测试自带流程，flowsJson 传空对象即空流程库。</summary>
    /// <param name="flowsJson">流程夹具，空对象即空流程库。</param>
    /// <param name="seedCatalog">是否预置并选中 fake 模型。</param>
    /// <param name="persistTasks">是否写任务存档并占用租约。</param>
    /// <param name="process">命令节点的进程边界。</param>
    /// <param name="root">工作目录根，固定内存路径。</param>
    /// <param name="files">内存文件访问，同一工作目录装配多次时传入同一实例。</param>
    /// <param name="leases">内存任务租约，与 files 一并传入以共享同一工作区。</param>
    /// <param name="realRunners">文件与等待型节点是否使用真实运行器。</param>
    /// <param name="time">固定时钟。</param>
    public static ErrorOr<TestEnvironment> TryCreate(
        string? flowsJson = null,
        bool seedCatalog = true,
        bool persistTasks = false,
        IProcessRunner? process = null,
        string? root = null,
        InMemoryWorkspaceFiles? files = null,
        InMemoryTaskLeaseStores? leases = null,
        bool realRunners = false,
        TimeProvider? time = null)
    {
        root ??= FixedTestRoot.Of("integration");
        InMemoryWorkspaceFiles workspace = files ?? new InMemoryWorkspaceFiles();
        InMemoryTaskLeaseStores store = leases ?? new InMemoryTaskLeaseStores();

        KuroePaths paths = KuroePaths.At(root);
        string? flowsText = flowsJson ?? TestFlowFile;
        if (flowsText is not null)
        {
            WriteFlowFiles(workspace, paths, flowsText);
        }

        var services = new ServiceCollection();
        services.AddLogging();
        var runner = new FakeRunner();
        TimeProvider clock = time ?? new StubTimeProvider(TestTime.At);

        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            paths,
            Options(workspace, store, persistTasks, clock));
        if (composition.IsError)
        {
            return composition.ErrorsOrEmptyList;
        }

        // 真实运行器的装配在组合结果可用之后建立，命令节点仍走进程边界
        FlowNodeExecutionRunners? executionRunners = realRunners
            ? RealRunners(composition.Value, runner, process ?? new ProcessRunner(), clock)
            : null;
        ErrorOr<Success> graph = services.AddKuroeGraphFlows(
            composition.Value,
            CreateGraphOptions(process, runner, executionRunners));
        if (graph.IsError)
        {
            return graph.ErrorsOrEmptyList;
        }

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, Path.Combine(root, "source"));
        if (assistant.IsError)
        {
            return assistant.ErrorsOrEmptyList;
        }

        // 替身执行器替换真实执行与恢复能力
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
        // 不写存档的装配不注册恢复服务
        if (persistTasks)
        {
            provider.GetRequiredService<ITaskRestoreService>()
                .Restore()
                .Merge(provider.GetRequiredService<DialogueHost>().Restore());
        }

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

        return new TestEnvironment(root, workspace, store, provider, runner);
    }

    /// <summary>装配选项：内存文件存取、内存租约与固定时钟。</summary>
    /// <param name="files">内存文件访问。</param>
    /// <param name="leases">内存任务租约。</param>
    /// <param name="persistTasks">是否写任务存档并占用租约。</param>
    /// <param name="time">固定时钟。</param>
    public static KuroeCompositionOptions Options(
        InMemoryWorkspaceFiles files,
        InMemoryTaskLeaseStores leases,
        bool persistTasks = false,
        TimeProvider? time = null) => new()
        {
            PersistTasks = persistTasks,
            Files = files,
            LeaseStores = leases.Create,
            Time = time ?? new StubTimeProvider(TestTime.At),
        };

    public static TestEnvironment Create(
        string? flowsJson = null,
        bool seedCatalog = true,
        bool persistTasks = false,
        IProcessRunner? process = null,
        string? root = null,
        InMemoryWorkspaceFiles? files = null,
        InMemoryTaskLeaseStores? leases = null,
        bool realRunners = false,
        TimeProvider? time = null)
    {
        TestEnvironment environment = TryCreate(
            flowsJson,
            seedCatalog,
            persistTasks,
            process,
            root,
            files,
            leases,
            realRunners,
            time).ThrowIfError();
        TestContext.Current.TestOutputHelper?.WriteLine($"工作目录：{environment.Root}");

        return environment;
    }

    /// <summary>把测试夹具按顶层字段写成节点库、流程与宿主开始输入表，空对象不写文件。</summary>
    private static void WriteFlowFiles(InMemoryWorkspaceFiles files, KuroePaths paths, string text)
    {
        text = LlmTestDefaults.ApplyJson(text);
        text = FlowTestDefaults.EnsureFromInputsJson(text);
        files.AddDirectory(paths.ConfigDirectory);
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
        Submit(new StartInputs(new PortName("目标"), goal), flow);

    /// <summary>按开始输入表提交任务，未点名时用测试默认写入的那条流程。</summary>
    public TaskId Submit(StartInputs inputs, FlowName? flow = null)
    {
        FlowName name = flow ?? new FlowName("默认");
        ErrorOr<TaskSnapshot> submitted = Tasks.Submit(inputs, name, null);
        if (submitted.IsSuccess)
        {
            return submitted.Value.Id;
        }

        FlowFailure? failure = FlowCatalog.Failures.FirstOrDefault(candidate => candidate.Name == name);
        if (failure is not null)
        {
            throw new InvalidOperationException(string.Join("；", failure.Errors.Select(error => error.Description)));
        }

        return submitted.ThrowIfError().Id;
    }

    public TaskSnapshot Snapshot(TaskId id) => TaskReader.Find(id).ThrowIfError();

    /// <summary>等到任务满足条件为止。</summary>
    public TaskSnapshot Wait(TaskId id, TaskPredicate condition) => _waiter.Wait(id, condition);

    /// <summary>等到任务满足条件为止。等待期间让出测试线程。</summary>
    public Task<TaskSnapshot> WaitAsync(TaskId id, TaskPredicate condition) => _waiter.WaitAsync(id, condition);

    /// <summary>等任务不再自动推进：已完成、阻塞、终止或暂停，且没有在跑执行。停在等待节点不构成收口。</summary>
    public TaskSnapshot Settle(TaskId id) => _waiter.Settle(id);

    /// <summary>等任务不再自动推进：已完成、阻塞、终止或暂停，且没有在跑执行。停在等待节点不构成收口。</summary>
    public Task<TaskSnapshot> SettleAsync(TaskId id) => _waiter.SettleAsync(id);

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
    /// <summary>出错时把全部错误码与说明拼进异常信息。</summary>
    public static T ThrowIfError<T>(this ErrorOr<T> result) =>
        result.IsError
            ? throw new InvalidOperationException(
                string.Join("；", result.ErrorsOrEmptyList.Select(error => $"{error.Code} {error.Description}")))
            : result.Value;

    public static void ThrowIfError(this ErrorOr<Success> result)
    {
        if (result.IsError)
        {
            throw new InvalidOperationException(
                string.Join("；", result.ErrorsOrEmptyList.Select(error => $"{error.Code} {error.Description}")));
        }
    }
}
