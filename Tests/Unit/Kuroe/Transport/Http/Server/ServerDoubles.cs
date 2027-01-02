using ErrorOr;
using Xunit;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Http.Server.Tests;

/// <summary>会话替身：恢复报告、各能力端口与启动摘要由测试给出，释放时记进调用序列，并记录事件订阅数。</summary>
internal sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : IKuroeSession
{
    private Action<ExecutionNotice>? _notified;
    private Action<DialogueTurnArrival>? _turnCompleted;
    private Action<TaskId>? _taskChanged;
    private Action<DialogueStreamUpdate>? _streamChanged;

    /// <summary>是否已恢复。</summary>
    public bool Restored { get; private set; }

    /// <summary>是否已释放。</summary>
    public bool Disposed { get; private set; }

    /// <summary>各事件当前订阅数。</summary>
    public (int Notified, int TurnCompleted, int TaskChanged, int StreamChanged) Subscribers
    {
        get
        {
            lock (_subscribersGate)
            {
                return (_notified?.GetInvocationList().Length ?? 0,
                    _turnCompleted?.GetInvocationList().Length ?? 0,
                    _taskChanged?.GetInvocationList().Length ?? 0,
                    _streamChanged?.GetInvocationList().Length ?? 0);
            }
        }
    }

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
    public StartupSummary Summary { get; set; } = new("示例模型", 1, 2, 3, 4);

    /// <inheritdoc/>
    public DateTimeOffset Now { get; set; } = ServerSnapshots.Created;

    private readonly Lock _subscribersGate = new();
    private TaskCompletionSource _subscribersChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? Notified
    {
        add
        {
            lock (_subscribersGate)
            {
                _notified += value;
            }

            OnSubscribersChanged();
        }

        remove
        {
            lock (_subscribersGate)
            {
                _notified -= value;
            }

            OnSubscribersChanged();
        }
    }

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted
    {
        add
        {
            lock (_subscribersGate)
            {
                _turnCompleted += value;
            }

            OnSubscribersChanged();
        }

        remove
        {
            lock (_subscribersGate)
            {
                _turnCompleted -= value;
            }

            OnSubscribersChanged();
        }
    }

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged
    {
        add
        {
            lock (_subscribersGate)
            {
                _taskChanged += value;
            }

            OnSubscribersChanged();
        }

        remove
        {
            lock (_subscribersGate)
            {
                _taskChanged -= value;
            }

            OnSubscribersChanged();
        }
    }

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged
    {
        add
        {
            lock (_subscribersGate)
            {
                _streamChanged += value;
            }

            OnSubscribersChanged();
        }

        remove
        {
            lock (_subscribersGate)
            {
                _streamChanged -= value;
            }

            OnSubscribersChanged();
        }
    }

    /// <summary>等到全部订阅解除。</summary>
    public async Task WaitForNoSubscribersAsync()
    {
        while (true)
        {
            Task wait;
            lock (_subscribersGate)
            {
                if (_notified is null && _turnCompleted is null && _taskChanged is null && _streamChanged is null)
                {
                    return;
                }

                wait = _subscribersChanged.Task;
            }

            await wait.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    private void OnSubscribersChanged()
    {
        TaskCompletionSource previous;
        lock (_subscribersGate)
        {
            previous = _subscribersChanged;
            _subscribersChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        previous.TrySetResult();
    }

    /// <inheritdoc/>
    public TaskLoadReport Restore()
    {
        Restored = true;

        return report();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Disposed = true;
        calls.Add("session");

        return ValueTask.CompletedTask;
    }

    /// <summary>模拟后台通知到达。</summary>
    public void Raise(ExecutionNotice notice) => _notified?.Invoke(notice);

    /// <summary>模拟一轮后台对话结束。</summary>
    public void RaiseTurn(DialogueTurnArrival arrival) => _turnCompleted?.Invoke(arrival);

    /// <summary>模拟任务状态变化。</summary>
    public void RaiseTask(TaskId task) => _taskChanged?.Invoke(task);

    /// <summary>模拟会话流式更新。</summary>
    public void RaiseStream(DialogueStreamUpdate update) => _streamChanged?.Invoke(update);
}

/// <summary>等待交付端口替身：记下每次交付的参数，按用例给出的错误集合返回，没有给出即交付成立。</summary>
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

    private ErrorOr<Success> Next() =>
        Results.TryDequeue(out List<Error>? errors) ? errors : Result.Success;

    /// <summary>一次交付调用的参数。</summary>
    public sealed record Delivery(string Kind, TaskId Task, string? NodePath, string? Answer);
}

/// <summary>任务动作端口替身：记下每次动作与参数，按用例给出的结果返回，没有给出即动作成立。</summary>
internal sealed class StubTaskActions : ITaskActionPort
{
    /// <summary>动作调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>提交时收到的流程。</summary>
    public FlowTemplateView? SubmittedFlow { get; private set; }

    /// <summary>提交时收到的开始输入。</summary>
    public StartInputs? SubmittedInputs { get; private set; }

    /// <summary>动作收到的任务号。</summary>
    public TaskId? LastTask { get; private set; }

    /// <summary>改标题时收到的新标题。</summary>
    public string? RenamedTitle { get; private set; }

    /// <summary>停止执行时收到的执行号。</summary>
    public ExecutionId? StoppedExecution { get; private set; }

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

        return errors.Count > 0 ? [.. errors] : ServerSnapshots.Task();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Pause(TaskId task) => Record("pause", task);

    /// <inheritdoc/>
    public ErrorOr<Success> ResumeTask(TaskId task) => Record("resume", task);

    /// <inheritdoc/>
    public ErrorOr<Success> StopTask(TaskId task) => Record("stopTask", task);

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId task, string title)
    {
        Calls.Add("rename");
        LastTask = task;
        RenamedTitle = title;

        return Outcome();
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
    public ErrorOr<Success> StopExecution(ExecutionId execution)
    {
        Calls.Add("stopExecution");
        StoppedExecution = execution;

        return Outcome();
    }

    private ErrorOr<Success> Record(string name, TaskId task)
    {
        Calls.Add(name);
        LastTask = task;

        return Outcome();
    }

    private IReadOnlyList<Error> Next() =>
        Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : [];

    private ErrorOr<Success> Outcome() => Next() is { Count: > 0 } errors ? [.. errors] : Result.Success;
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

    /// <summary>导入时收到路径的文件名。</summary>
    public string? ImportedFileName => ImportedFile is null ? null : Path.GetFileName(ImportedFile);

    /// <summary>导入时读到的文件内容。</summary>
    public byte[]? ImportedContent { get; private set; }

    /// <summary>导入返回的错误集合，没有给出即导入成立。</summary>
    public Queue<IReadOnlyList<Error>> ImportResults { get; } = new();

    /// <summary>重新读取返回的错误集合，没有给出即读取成立。</summary>
    public Queue<IReadOnlyList<Error>> ReloadResults { get; } = new();

    /// <inheritdoc/>
    public ErrorOr<FlowImportView> Import(string source)
    {
        Calls.Add("import");
        ImportedFile = source;
        ImportedContent = File.Exists(source) ? File.ReadAllBytes(source) : null;
        if (ImportResults.TryDequeue(out IReadOnlyList<Error>? errors))
        {
            return [.. errors];
        }

        return new FlowImportView("流程文件", 2, 3, ["说明"]);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Reload()
    {
        Calls.Add("reload");

        return ReloadResults.TryDequeue(out IReadOnlyList<Error>? errors) ? [.. errors] : Result.Success;
    }
}

/// <summary>助手会话端口替身：按用例给出的会话与历史返回，记下每次动作与参数。</summary>
internal sealed class StubAssistantSessions : IAssistantSessions
{
    /// <summary>动作调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>动作收到的任务号。</summary>
    public TaskId? LastTask { get; private set; }

    /// <summary>当前会话，为空即没有当前会话。</summary>
    public SessionView? CurrentSession { get; set; }

    /// <summary>全部会话。</summary>
    public List<SessionView> Sessions { get; } = [];

    /// <summary>可切换的模式。</summary>
    public IReadOnlyList<SessionModeView> Modes { get; set; } = [new("read", "只读"), new("edit", "更改")];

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
    public ErrorOr<SessionView> Create()
    {
        Calls.Add("create");
        if (Next() is { Count: > 0 } errors)
        {
            return [.. errors];
        }

        SessionView created = ServerSnapshots.Session();
        CurrentSession = created;
        Sessions.Insert(0, created);

        return created;
    }

    /// <inheritdoc/>
    public ErrorOr<Success> SwitchSession(TaskId id) => Record("select", id);

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeMode(TaskId id, string modeKey)
    {
        Mode = modeKey;

        return Record("selectMode", id);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeTools(TaskId id, string tools)
    {
        Tools = tools;

        return Record("changeTools", id);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId id, string title)
    {
        Renamed = title;

        return Record("rename", id);
    }

    /// <inheritdoc/>
    public Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id)
    {
        Calls.Add("history");
        LastTask = id;
        if (HistoryErrors.Count > 0)
        {
            return Task.FromResult<ErrorOr<DialogueHistoryView>>([.. HistoryErrors]);
        }

        return Task.FromResult<ErrorOr<DialogueHistoryView>>(HistoryView ?? new DialogueHistoryView([], [], []));
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> Send(TaskId id, string input)
    {
        Sent = input;

        return Task.FromResult(Record("send", id));
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> DeleteAsync(TaskId id) => Task.FromResult(Record("delete", id));

    private ErrorOr<Success> Record(string name, TaskId id)
    {
        Calls.Add(name);
        LastTask = id;

        return Next() is { Count: > 0 } errors ? [.. errors] : Result.Success;
    }

    private IReadOnlyList<Error>? Next() => Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : null;
}

/// <summary>目录端口替身：按用例给出的目录返回，记下每次维护动作与参数。</summary>
internal sealed class StubCatalogPort : ICatalogPort
{
    /// <summary>维护调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>目录快照。</summary>
    public CatalogView Snapshot { get; set; } = new(
        [new ProviderEntry("提供商", "https://example.invalid/v1", false)],
        [new ModelEntry("模型", "提供商", "上游模型", true)],
        "模型");

    /// <summary>动作收到的参数。</summary>
    public List<string> Arguments { get; } = [];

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

    /// <summary>非空时导出把内容真实写入给定路径，供内容导出下载用例使用。</summary>
    public bool WriteExport { get; set; }

    /// <summary>导出时写出的内容。</summary>
    public string ExportedContent { get; set; } = """{"providers":[],"models":[]}""";

    /// <summary>导入时读到的文件内容。</summary>
    public string? ImportedContent { get; private set; }

    /// <summary>导入时收到路径的文件名。</summary>
    public string? ImportedFileName { get; private set; }

    /// <inheritdoc/>
    public CatalogView Read() => Snapshot;

    /// <inheritdoc/>
    public ErrorOr<Success> AddProvider(string name, string endpoint, string credential) =>
        Record("addProvider", name, endpoint, credential);

    /// <inheritdoc/>
    public ErrorOr<Success> SetProviderKey(string provider, string credential) =>
        Record("setProviderKey", provider, credential);

    /// <inheritdoc/>
    public ErrorOr<Success> RemoveProvider(string provider) => Record("removeProvider", provider);

    /// <inheritdoc/>
    public ErrorOr<Success> AddModel(string model, string provider, string providerModel) =>
        Record("addModel", model, provider, providerModel);

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> SelectModel(string model)
    {
        Calls.Add("selectModel");
        Arguments.Add(model);
        if (Next() is { Count: > 0 } errors)
        {
            return [.. errors];
        }

        return new ModelSelectionView(SelectionChanged, SelectionEffect);
    }

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> UnselectModel()
    {
        Calls.Add("unselectModel");
        if (Next() is { Count: > 0 } errors)
        {
            return [.. errors];
        }

        return new ModelSelectionView(SelectionChanged, SelectionEffect);
    }

    /// <inheritdoc/>
    public ErrorOr<ModelRemovalView> RemoveModel(string model)
    {
        Calls.Add("removeModel");
        Arguments.Add(model);
        if (Next() is { Count: > 0 } errors)
        {
            return [.. errors];
        }

        return new ModelRemovalView(RemovalEffect, RemovalFailures);
    }

    /// <inheritdoc/>
    public ErrorOr<string> Export(string target)
    {
        Calls.Add("export");
        Arguments.Add(target);
        if (Next() is { Count: > 0 } errors)
        {
            return [.. errors];
        }

        if (WriteExport)
        {
            File.WriteAllText(target, ExportedContent);

            return target;
        }

        return "导出文件";
    }

    /// <inheritdoc/>
    public ErrorOr<CatalogImportView> Import(string source)
    {
        Calls.Add("import");
        Arguments.Add(source);
        ImportedFileName = Path.GetFileName(source);
        ImportedContent = File.Exists(source) ? File.ReadAllText(source) : null;
        if (Next() is { Count: > 0 } errors)
        {
            return [.. errors];
        }

        return new CatalogImportView(source, Notes, Placeholders);
    }

    private ErrorOr<Success> Record(string name, params string[] arguments)
    {
        Calls.Add(name);
        Arguments.AddRange(arguments);
        IReadOnlyList<Error>? errors = Next();

        return errors is { Count: > 0 } ? [.. errors] : Result.Success;
    }

    private IReadOnlyList<Error>? Next() => Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : null;
}

/// <summary>设置端口替身：按用例给出的各节与影响返回，记下每次写入与删除的参数。</summary>
internal sealed class StubSettingsPort : ISettingsPort
{
    /// <summary>写入与删除的调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>各配置节。</summary>
    public List<SettingSectionView> SettingSections { get; } = [];

    /// <summary>不可写的路径。</summary>
    public HashSet<string> ReadOnlyPaths { get; } = new(StringComparer.Ordinal);

    /// <summary>动作收到的参数。</summary>
    public List<string> Arguments { get; } = [];

    /// <summary>动作交出的改动影响。</summary>
    public ChangeEffectView Effect { get; set; } = new(true, false, true);

    /// <summary>动作返回的错误集合，没有给出即动作成立。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public string UserLayerFile => "用户层文件";

    /// <inheritdoc/>
    public IReadOnlyList<SettingSectionView> Sections() => SettingSections;

    /// <inheritdoc/>
    public bool Editable(string path) => !ReadOnlyPaths.Contains(path);

    /// <inheritdoc/>
    public bool FromUserLayer(string path) => false;

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Change(string path, string value)
    {
        Calls.Add("set");
        Arguments.Add(path);
        Arguments.Add(value);
        IReadOnlyList<Error>? errors = Next();

        return errors is { Count: > 0 } ? [.. errors] : Effect;
    }

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Clear(string path)
    {
        Calls.Add("clear");
        Arguments.Add(path);
        IReadOnlyList<Error>? errors = Next();

        return errors is { Count: > 0 } ? [.. errors] : Effect;
    }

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

/// <summary>任务查询替身：按用例给出的任务快照与错误返回。</summary>
internal sealed class StubTaskReader : ITaskReader
{
    /// <summary>任务快照，按任务号查找。</summary>
    public List<TaskSnapshot> Tasks { get; } = [];

    /// <summary>列表概要。</summary>
    public List<TaskSummary> TaskSummaries { get; } = [];

    /// <summary>在跑的执行。</summary>
    public List<ExecutionSnapshot> Live { get; } = [];

    /// <summary>查询返回的错误集合，没有给出即按内存找。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Find(TaskId id) =>
        Next() switch
        {
            { } errors => [.. errors],
            null => Tasks.FirstOrDefault(snapshot => snapshot.Id == id) is { } found
                ? found
                : [Error.NotFound(FlowErrorCodes.TaskNotFound, "任务不存在。")],
        };

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> FindByReference(string reference) =>
        Next() switch
        {
            { } errors => [.. errors],
            null => Tasks.FirstOrDefault(snapshot => snapshot.Id.MatchesShort(reference)) is { } found
                ? found
                : [Error.NotFound(FlowErrorCodes.TaskNotFound, "任务不存在。")],
        };

    /// <inheritdoc/>
    public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) =>
        Next() switch
        {
            { } errors => [.. errors],
            null => Tasks.SelectMany(snapshot => snapshot.Executions)
                .FirstOrDefault(execution => execution.Id == id) is { } found
                ? found
                : [Error.NotFound(FlowErrorCodes.ExecutionNotFound, "执行不存在。")],
        };

    /// <inheritdoc/>
    public ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id) =>
        Next() switch
        {
            { } errors => [.. errors],
            null => Tasks
                .SelectMany(snapshot => snapshot.Executions.Select(execution => (snapshot, execution)))
                .FirstOrDefault(pair => pair.execution.Id == id) is { snapshot: { } task, execution: { } execution }
                ? (task, execution)
                : [Error.NotFound(FlowErrorCodes.ExecutionNotFound, "执行不存在。")],
        };

    /// <inheritdoc/>
    public IReadOnlyList<ExecutionSnapshot> LiveExecutions() => Live;

    /// <inheritdoc/>
    public IReadOnlyList<TaskSnapshot> Snapshots() => Tasks;

    /// <inheritdoc/>
    public IReadOnlyList<TaskSummary> Summaries() => TaskSummaries;

    private IReadOnlyList<Error>? Next() =>
        Results.TryDequeue(out IReadOnlyList<Error>? errors) && errors.Count > 0 ? errors : null;
}
