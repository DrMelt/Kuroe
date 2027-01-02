using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console.Tests;

/// <summary>会话替身：恢复报告、页面内容、各能力端口与启动摘要由测试给出，释放时记进调用序列。</summary>
internal sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : IKuroeSession
{
    public bool Restored { get; private set; }

    public bool Disposed { get; private set; }

    /// <summary>释放时抛出的异常，未给出时正常释放。</summary>
    public Exception? DisposeFailure { get; set; }

    /// <inheritdoc/>
    public IPendingDelivery Delivery { get; set; } = new StubPendingDelivery();

    /// <inheritdoc/>
    public ITaskActionPort Actions { get; set; } = new StubTaskActions();

    /// <inheritdoc/>
    public IFlowTemplates Flows { get; set; } = new StubFlowTemplates();

    /// <inheritdoc/>
    public IFlowLibraryPort Library { get; set; } = new StubFlowLibrary();

    /// <inheritdoc/>
    public IAssistantSessions Assistant { get; set; } = new StubAssistantSessions();

    /// <inheritdoc/>
    public ICatalogPort Catalog { get; set; } = new StubCatalogPort();

    /// <inheritdoc/>
    public ISettingsPort Settings { get; set; } = new StubSettingsPort();

    /// <inheritdoc/>
    public ITaskReader Tasks { get; set; } = new StubTaskReader();

    /// <inheritdoc/>
    public IToolCatalog Tools { get; set; } = new StubToolCatalog();

    /// <inheritdoc/>
    public StartupSummary Summary { get; } = new("示例模型", 1, 1, 1, 1);

    /// <inheritdoc/>
    public DateTimeOffset Now { get; set; } = TaskSnapshots.Created;

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? Notified;

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted;

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged;

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    public TaskLoadReport Restore()
    {
        Restored = true;

        return report();
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        calls.Add("session");
        if (DisposeFailure is { } failure)
        {
            throw failure;
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>模拟后台通知到达。</summary>
    public void Raise(ExecutionNotice notice) => Notified?.Invoke(notice);

    /// <summary>模拟一轮后台对话结束的到达。</summary>
    public void RaiseTurn(DialogueTurnArrival arrival) => TurnCompleted?.Invoke(arrival);

    /// <summary>模拟任务状态变化的到达。</summary>
    public void RaiseTask(TaskId task) => TaskChanged?.Invoke(task);

    /// <summary>模拟会话流式更新的到达。</summary>
    public void RaiseStream(DialogueStreamUpdate update) => StreamChanged?.Invoke(update);
}

/// <summary>页面内容替身：任何页面都给出同一行，没有命令也没有快照。</summary>
internal sealed class StubPageContent : IPageContent
{
    /// <summary>正文行文案。</summary>
    public const string Line = "页面内容替身。";

    /// <inheritdoc/>
    public Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default) =>
        Task.FromResult(PageDocument.Text([PageLine.Plain(Line)]));
}

/// <summary>交付端口替身：记下每次交付的参数，按用例给出的错误集合返回，没有给出即交付成立。</summary>
internal sealed class StubPendingDelivery : IPendingDelivery
{
    /// <summary>交付调用，按调用顺序。</summary>
    public List<Delivery> Calls { get; } = [];

    /// <summary>每次交付返回的错误集合，用完即按交付成立处理。</summary>
    public Queue<List<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public ErrorOr<Success> Answer(TaskId task, string nodePath, string answer)
    {
        Calls.Add(new Delivery("answer", task, nodePath, answer));

        return Next();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Approve(TaskId task)
    {
        Calls.Add(new Delivery("approve", task, null, null));

        return Next();
    }

    /// <summary>取下一次交付的错误集合，没有给出即交付成立。</summary>
    private ErrorOr<Success> Next() =>
        Results.TryDequeue(out List<Error>? errors) ? errors : Result.Success;

    /// <summary>一次交付调用的参数。</summary>
    /// <param name="Kind">交付种类：回答或批准。</param>
    /// <param name="Task">任务号。</param>
    /// <param name="NodePath">被回答的节点路径，批准时为空。</param>
    /// <param name="Answer">回答内容，批准时为空。</param>
    public sealed record Delivery(string Kind, TaskId Task, string? NodePath, string? Answer);
}

/// <summary>任务动作端口替身：记下每次动作，按用例给出的结果返回，没有给出即动作成立。</summary>
internal sealed class StubTaskActions : ITaskActionPort
{
    /// <summary>动作调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>提交时收到的开始输入。</summary>
    public StartInputs? SubmittedInputs { get; private set; }

    /// <summary>提交时收到的流程模板。</summary>
    public FlowTemplateView? SubmittedFlow { get; private set; }

    /// <summary>改标题时收到的新标题。</summary>
    public string? RenamedTitle { get; private set; }

    /// <summary>清理时返回的任务数。</summary>
    public int ClearedCount { get; set; }

    /// <summary>动作返回的错误集合，没有给出即动作成立。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs)
    {
        Calls.Add("submit");
        SubmittedFlow = flow;
        SubmittedInputs = inputs;
        IReadOnlyList<Error> errors = Next();

        return errors.Count > 0 ? [.. errors] : TaskSnapshots.Settled(1);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Pause(TaskId task) => Record("pause");

    /// <inheritdoc/>
    public ErrorOr<Success> ResumeTask(TaskId task) => Record("resume");

    /// <inheritdoc/>
    public ErrorOr<Success> StopTask(TaskId task) => Record("stopTask");

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId task, string title)
    {
        RenamedTitle = title;

        return Record("rename");
    }

    /// <inheritdoc/>
    public ErrorOr<IReadOnlyList<TaskId>> ClearSettled()
    {
        Calls.Add("clear");
        IReadOnlyList<Error> errors = Next();
        if (errors.Count > 0)
        {
            return [.. errors];
        }

        return new List<TaskId>([.. Enumerable.Range(1, ClearedCount).Select(index => new TaskId(index))]);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> StopExecution(ExecutionId execution) =>
        Record("stopExecution");

    /// <summary>记下一次动作，按用例给出的结果返回。</summary>
    private ErrorOr<Success> Record(string name)
    {
        Calls.Add(name);
        IReadOnlyList<Error> errors = Next();

        return errors.Count > 0 ? [.. errors] : Result.Success;
    }

    /// <summary>取下一次动作的错误集合，没有给出即动作成立。</summary>
    private IReadOnlyList<Error> Next() =>
        Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : [];
}

/// <summary>流程模板目录替身：按用例给出的模板集合返回。</summary>
internal sealed class StubFlowTemplates(params FlowTemplateView[] templates) : IFlowTemplates
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() => templates;
}

/// <summary>流程库替身：记下导入与重新读取，按用例给出的结果返回。</summary>
internal sealed class StubFlowLibrary : IFlowLibraryPort
{
    /// <summary>导入与重新读取的调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>导入时收到的文件路径。</summary>
    public string? ImportedFile { get; private set; }

    /// <summary>导入返回的错误集合，没有给出即导入成立。</summary>
    public Queue<IReadOnlyList<Error>> ImportResults { get; } = new();

    /// <summary>重新读取返回的错误集合，没有给出即读取成立。</summary>
    public Queue<IReadOnlyList<Error>> ReloadResults { get; } = new();

    /// <summary>导入成立时交出的安装目标。</summary>
    public string Target { get; set; } = "流程文件";

    /// <summary>导入成立时交出的逐条说明。</summary>
    public IReadOnlyList<string> Notes { get; set; } = [];

    /// <inheritdoc/>
    public ErrorOr<FlowImportView> Import(string source)
    {
        Calls.Add("import");
        ImportedFile = source;
        if (ImportResults.TryDequeue(out IReadOnlyList<Error>? errors))
        {
            return [.. errors];
        }

        return new FlowImportView(Target, 1, 1, Notes);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Reload()
    {
        Calls.Add("reload");

        return ReloadResults.TryDequeue(out IReadOnlyList<Error>? errors) ? [.. errors] : Result.Success;
    }
}

/// <summary>助手会话端口替身：按用例给出的会话与历史返回，记下每次动作。</summary>
internal sealed class StubAssistantSessions : IAssistantSessions
{
    /// <summary>动作调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>当前会话，为空即没有当前会话。</summary>
    public SessionView? CurrentSession { get; set; }

    /// <summary>全部会话。</summary>
    public List<SessionView> Sessions { get; } = [];

    /// <summary>会话历史，没有给出时交出一份没有消息也没有错误的历史。</summary>
    public DialogueHistoryView? HistoryView { get; set; }

    /// <summary>历史读取失败的错误，没有给出即读取成立。</summary>
    public IReadOnlyList<Error> HistoryErrors { get; set; } = [];

    /// <summary>发送时收到的输入。</summary>
    public string? Sent { get; private set; }

    /// <summary>切换模式时收到的键。</summary>
    public string? Mode { get; private set; }

    /// <summary>修改工具清单时收到的文本。</summary>
    public string? Tools { get; private set; }

    /// <summary>改名时收到的标题。</summary>
    public string? Renamed { get; private set; }

    /// <summary>动作返回的错误集合，没有给出即动作成立。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    /// <summary>触发一条流式更新。</summary>
    public void RaiseStream(DialogueStreamUpdate update) => StreamChanged?.Invoke(update);

    /// <inheritdoc/>
    public SessionView? Active => CurrentSession;

    /// <inheritdoc/>
    public IReadOnlyList<SessionView> All() => Sessions;

    /// <inheritdoc/>
    public IReadOnlyList<SessionModeView> Modes =>
    [
        new("read", "只读"),
        new("edit", "更改"),
    ];

    /// <inheritdoc/>
    public ErrorOr<SessionView> Create()
    {
        Calls.Add("create");
        if (Next() is { } errors)
        {
            return [.. errors];
        }

        SessionView created = Session("新对话");
        CurrentSession = created;
        Sessions.Insert(0, created);

        return created;
    }

    /// <inheritdoc/>
    public ErrorOr<Success> SwitchSession(TaskId id)
    {
        Calls.Add("select");
        CurrentSession = Sessions.FirstOrDefault(session => session.Id == id) ?? CurrentSession;

        return Outcome();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeMode(TaskId id, string modeKey)
    {
        Calls.Add("selectMode");
        Mode = modeKey;

        return Outcome();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeTools(TaskId id, string tools)
    {
        Calls.Add("changeTools");
        Tools = tools;

        return Outcome();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId id, string title)
    {
        Calls.Add("rename");
        Renamed = title;

        return Outcome();
    }

    /// <inheritdoc/>
    public Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id)
    {
        Calls.Add("history");
        if (HistoryErrors.Count > 0)
        {
            return Task.FromResult<ErrorOr<DialogueHistoryView>>([.. HistoryErrors]);
        }

        return Task.FromResult<ErrorOr<DialogueHistoryView>>(HistoryView ?? new DialogueHistoryView([], [], []));
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> Send(TaskId id, string input)
    {
        Calls.Add("send");
        Sent = input;

        return Task.FromResult(Outcome());
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> DeleteAsync(TaskId id)
    {
        Calls.Add("delete");

        return Task.FromResult(Outcome());
    }

    /// <summary>按用例构造一个会话视图。</summary>
    /// <param name="title">会话标题。</param>
    /// <param name="busy">是否忙碌。</param>
    public static SessionView Session(string title, bool busy = false) =>
        new(
            new TaskId(1),
            title,
            "示例模型",
            "zh-CN",
            "read",
            "只读",
            "GetLocalTime\nKuroeInfo\nfile/read\nsource\ngit/read\ndotnet/read",
            TaskState.Running,
            busy,
            1,
            new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));

    /// <summary>取下一次动作的错误集合，没有给出即动作成立。</summary>
    private IReadOnlyList<Error>? Next() => Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : null;

    /// <summary>按用例给出的结果返回动作是否成立。</summary>
    private ErrorOr<Success> Outcome() => Next() is { } errors ? [.. errors] : Result.Success;
}

/// <summary>目录端口替身：按用例给出的目录返回，记下每次维护动作。</summary>
internal sealed class StubCatalogPort : ICatalogPort
{
    /// <summary>维护调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>目录快照。</summary>
    public CatalogView Snapshot { get; set; } = new([], [], null);

    /// <summary>导出时收到的目标路径。</summary>
    public string? ExportedTarget { get; private set; }

    /// <summary>导入时收到的来源路径。</summary>
    public string? ImportedSource { get; private set; }

    /// <summary>选择时收到的模型名。</summary>
    public string? SelectedModel { get; private set; }

    /// <summary>注销时收到的模型名。</summary>
    public string? RemovedModel { get; private set; }

    /// <summary>动作返回的错误集合，没有给出即动作成立。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <summary>注销模型时交出的改动影响。</summary>
    public ChangeEffectView RemovalEffect { get; set; } = ChangeEffectView.None;

    /// <summary>注销模型时交出的失败原因。</summary>
    public IReadOnlyList<Error> RemovalFailures { get; set; } = [];

    /// <summary>选择与取消选择时交出的改动影响。</summary>
    public ChangeEffectView SelectionEffect { get; set; } = ChangeEffectView.None;

    /// <summary>选择与取消选择是否改动了用户层。</summary>
    public bool SelectionChanged { get; set; } = true;

    /// <summary>导入后仍为占位符的提供商。</summary>
    public IReadOnlyList<string> Placeholders { get; set; } = [];

    /// <summary>导入时交出的逐条说明。</summary>
    public IReadOnlyList<string> Notes { get; set; } = [];

    /// <summary>导出时交出的目标路径。</summary>
    public string ExportPath { get; set; } = "导出文件";

    /// <inheritdoc/>
    public CatalogView Read() => Snapshot;

    /// <inheritdoc/>
    public ErrorOr<Success> AddProvider(string name, string endpoint, string credential) =>
        Record("addProvider");

    /// <inheritdoc/>
    public ErrorOr<Success> SetProviderKey(string provider, string credential) => Record("setProviderKey");

    /// <inheritdoc/>
    public ErrorOr<Success> RemoveProvider(string provider) => Record("removeProvider");

    /// <inheritdoc/>
    public ErrorOr<Success> AddModel(string model, string provider, string providerModel) => Record("addModel");

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> SelectModel(string model)
    {
        Calls.Add("selectModel");
        SelectedModel = model;
        if (Next() is { } errors)
        {
            return [.. errors];
        }

        return new ModelSelectionView(SelectionChanged, SelectionEffect);
    }

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> UnselectModel()
    {
        Calls.Add("unselectModel");
        if (Next() is { } errors)
        {
            return [.. errors];
        }

        return new ModelSelectionView(SelectionChanged, SelectionEffect);
    }

    /// <inheritdoc/>
    public ErrorOr<ModelRemovalView> RemoveModel(string model)
    {
        Calls.Add("removeModel");
        RemovedModel = model;
        if (Next() is { } errors)
        {
            return [.. errors];
        }

        return new ModelRemovalView(RemovalEffect, RemovalFailures);
    }

    /// <inheritdoc/>
    public ErrorOr<string> Export(string target)
    {
        Calls.Add("export");
        ExportedTarget = target;
        if (Next() is { } errors)
        {
            return [.. errors];
        }

        return ExportPath;
    }

    /// <inheritdoc/>
    public ErrorOr<CatalogImportView> Import(string source)
    {
        Calls.Add("import");
        ImportedSource = source;
        if (Next() is { } errors)
        {
            return [.. errors];
        }

        return new CatalogImportView(source, Notes, Placeholders);
    }

    /// <summary>记下一次动作，按用例给出的结果返回。</summary>
    private ErrorOr<Success> Record(string name)
    {
        Calls.Add(name);
        IReadOnlyList<Error>? errors = Next();

        return errors is null ? Result.Success : [.. errors];
    }

    /// <summary>取下一次动作的错误集合，没有给出即动作成立。</summary>
    private IReadOnlyList<Error>? Next() => Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : null;
}

/// <summary>设置端口替身：按用例给出的各节与影响返回，记下每次写入与删除。</summary>
internal sealed class StubSettingsPort : ISettingsPort
{
    /// <summary>写入与删除的调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>各配置节。</summary>
    public List<SettingSectionView> SettingSections { get; } = [];

    /// <summary>不可写的路径。</summary>
    public HashSet<string> ReadOnlyPaths { get; } = new(StringComparer.Ordinal);

    /// <summary>已在用户层设置的路径。</summary>
    public HashSet<string> UserLayerPaths { get; } = new(StringComparer.Ordinal);

    /// <summary>写入时收到的值。</summary>
    public string? Written { get; private set; }

    /// <summary>动作交出的改动影响。</summary>
    public ChangeEffectView Effect { get; set; } = ChangeEffectView.None;

    /// <summary>动作返回的错误集合，没有给出即动作成立。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public string UserLayerFile => "用户层文件";

    /// <inheritdoc/>
    public IReadOnlyList<SettingSectionView> Sections() => SettingSections;

    /// <inheritdoc/>
    public bool Editable(string path) => !ReadOnlyPaths.Contains(path);

    /// <inheritdoc/>
    public bool FromUserLayer(string path) => UserLayerPaths.Contains(path);

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Change(string path, string value)
    {
        Calls.Add("set");
        Written = value;
        IReadOnlyList<Error>? errors = Next();

        return errors is null ? Effect : [.. errors];
    }

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Clear(string path)
    {
        Calls.Add("clear");
        IReadOnlyList<Error>? errors = Next();

        return errors is null ? Effect : [.. errors];
    }

    /// <summary>取下一次动作的错误集合，没有给出即动作成立。</summary>
    private IReadOnlyList<Error>? Next() => Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : null;
}

/// <summary>工具目录替身：按用例给出的条目返回。</summary>
internal sealed class StubToolCatalog(params ToolCatalogEntry[] entries) : IToolCatalog
{
    /// <summary>可写路径前缀，按声明顺序。</summary>
    public IReadOnlyList<string> PrefixList { get; init; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<ToolCatalogEntry> All() => entries;

    /// <inheritdoc/>
    public IReadOnlyList<string> Prefixes() => PrefixList;
}

/// <summary>页命令替身：记下每次执行的页面路径、命令标识、快照与表单取值，按用例给出的动作改页面内容并返回给定的去向。</summary>
internal sealed class RecordingCommands : IPageCommandPort
{
    /// <summary>执行过的命令，按执行顺序。</summary>
    public List<Call> Calls { get; } = [];

    /// <summary>执行后要做的动作，供用例模拟命令交付后页面内容的变化。</summary>
    public Action? After { get; set; }

    /// <summary>命令返回的去向，没有给出即停留并重载当前页。</summary>
    public PageCommandOutcome Outcome { get; set; } = PageCommandOutcome.Stay;

    /// <inheritdoc/>
    public Task<PageCommandOutcome> ExecuteAsync(
        PageCommandKind command,
        PageCommandContext context,
        CancellationToken cancellationToken = default)
    {
        Calls.Add(new Call(command, context));
        After?.Invoke();

        return Task.FromResult(Outcome);
    }

    /// <summary>一次命令调用的参数：命令标识与命令上下文。</summary>
    /// <param name="Command">命令标识。</param>
    /// <param name="Context">命令上下文。</param>
    public sealed record Call(PageCommandKind Command, PageCommandContext Context)
    {
        /// <summary>命令所在页面路径。</summary>
        public PagePath? Page => Context.Page;

        /// <summary>该页展示的任务快照。</summary>
        public TaskSnapshot? Task => Context.Task;

        /// <summary>该页展示的执行快照。</summary>
        public ExecutionSnapshot? Execution => Context.Execution;

        /// <summary>命令作用的对象主体。</summary>
        public string? Subject => Context.Subject;

        /// <summary>命令附带的用户输入。</summary>
        public string? Text => Context.Text;

        /// <summary>命令附带的表单取值。</summary>
        public IReadOnlyList<string>? Values => Context.Values;
    }
}

/// <summary>界面替身：不接触真实终端，运行与释放都记进调用序列；可在运行结束时给出会话请求。</summary>
internal sealed class StubShell(List<string> calls, Func<TuiShellRequest?>? nextRequest = null) : ITuiShell
{
    public TuiShellRequest? Run()
    {
        calls.Add("shell");

        return nextRequest?.Invoke();
    }

    public void Dispose() => calls.Add("shell-disposed");
}
