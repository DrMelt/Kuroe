using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Notice;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.TaskModel.Runtime;

/// <summary>任务 = 一条长期执行线程：控制状态、开始输入、过程记录与全部执行。</summary>
public sealed class WorkTask : ITaskFlowHost
{
    private readonly List<IExecution> _executions = [];
    private IExecution[] _executionsSnapshot = [];
    private readonly DateTimeOffset _createdAt;
    private readonly TimeProvider _time;
    private readonly List<ProcessRecordEntry> _recordEntries = [];
    private readonly Lock _changeNotificationGate = new();
    private DateTimeOffset _lastChangedNotification = DateTimeOffset.MinValue;
    private readonly FlowProvider _provider;
    private readonly IFlowState _state;
    private string _title;
    private DateTimeOffset _lastActivityAt;
    private TaskLifecycle _lifecycle = TaskLifecycle.Active;
    private int _controlVersion;
    private bool _completed;
    private readonly IExecutionRuntime _executionRuntime;
    private readonly IFlowDefinitionRecord? _flowSnapshot;

    /// <summary>建立一个尚未启动的新任务。</summary>
    public WorkTask(
        TaskRegistry registry,
        IExecutionRuntime executions,
        TaskId id,
        StartInputs inputs,
        FlowTexts startTexts,
        string title,
        FlowProvider provider,
        IFlowState state,
        IFlowDefinitionRecord? definition,
        TimeProvider time)
    {
        _time = time;
        Registry = registry;
        _executionRuntime = executions;
        Id = id;
        Inputs = inputs;
        StartTexts = startTexts;
        _provider = provider;
        _state = state;
        _flowSnapshot = definition;
        _createdAt = time.GetUtcNow();
        _lastActivityAt = _createdAt;
        _title = title;
        provider.StateBinder?.Bind(this);
    }

    private WorkTask(
        TaskRegistry registry,
        IExecutionRuntime executions,
        TaskRecord record,
        FlowProvider provider,
        IFlowState state,
        FlowTexts startTexts,
        IReadOnlyList<IExecution> executionsFromRecord,
        TimeProvider time)
    {
        _time = time;
        Registry = registry;
        _executionRuntime = executions;
        Id = record.Identity.Id;
        Inputs = state.Inputs;
        StartTexts = startTexts;
        _provider = provider;
        _state = state;
        _flowSnapshot = record.Flow.Definition;
        _createdAt = record.Identity.CreatedAt;
        _lastActivityAt = record.Identity.LastActivityAt;
        _title = record.Identity.Title;
        _lifecycle = record.Lifecycle;
        _completed = record.Completed;
        _recordEntries.AddRange(record.RecordEntries);

        foreach (IExecution execution in executionsFromRecord)
        {
            AttachExecution(execution);
        }

        provider.StateBinder?.Bind(this);
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "从存档恢复。");
    }

    /// <summary>从存档恢复任务。执行列表由具体流程实现重建。</summary>
    public static WorkTask Restore(
        TaskRegistry registry,
        IExecutionRuntime executions,
        TaskRecord record,
        FlowProvider provider,
        IFlowState state,
        FlowTexts startTexts,
        IReadOnlyList<IExecution> executionsFromRecord,
        TimeProvider time) =>
        new(registry, executions, record, provider, state, startTexts, executionsFromRecord, time);

    /// <summary>任务标识。</summary>
    public TaskId Id { get; }

    /// <summary>任务创建时刻。</summary>
    public DateTimeOffset CreatedAt => _createdAt;

    /// <summary>最近活动时刻。</summary>
    public DateTimeOffset LastActivityAt => _lastActivityAt;

    /// <summary>提交时锁定的流程定义，写存档时使用。</summary>
    internal IFlowDefinitionRecord? FlowSnapshot => _flowSnapshot;

    /// <summary>流程运行状态，由具体流程实现解释。</summary>
    public IFlowState FlowState => _state;

    /// <summary>任务所属的流程实现端口集合。</summary>
    internal FlowProvider Provider => _provider;

    /// <summary>任务的流程控制工厂。</summary>
    IFlowControlFactory ITaskFlowHost.Controls => _provider.Controls;

    /// <summary>任务启动后的流程控制实例，命令由运行期引擎转发给 <see cref="IFlowControl"/>。</summary>
    public IFlowControl? Control { get; private set; }

    /// <summary>接上控制实例。</summary>
    void ITaskFlowHost.AttachControl(IFlowControl control) => Control = control;

    /// <summary>任务推进循环已退出，任务真正走完。瞬态的 <see cref="TaskState.Done"/> 快照不代表此值为真。</summary>
    public bool Completed
    {
        get
        {
            lock (Gate)
            {
                return _completed;
            }
        }
    }
    /// <summary>标记任务已走完。要求持有 <see cref="Gate"/>。</summary>
    void ITaskFlowContext.MarkCompleted()
    {
        _completed = true;
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "任务完成。");
    }

    /// <summary>通知任务状态已变，存档捕获与观察方据此读取新状态。</summary>
    internal void NotifyChanged() => Registry.ReportChanged(Id);

    /// <inheritdoc/>
    void ITaskFlowContext.NotifyChanged() => NotifyChanged();

    /// <summary>任务所属的任务域。</summary>
    internal TaskRegistry Registry { get; }

    /// <summary>提交时按开始端口给出的输入。</summary>
    public StartInputs Inputs { get; }

    /// <summary>任务启动时的开始端口文本。</summary>
    public FlowTexts StartTexts { get; }

    /// <summary>在任务状态锁下执行一段操作。状态改动都要经它串行。</summary>
    public T UnderLock<T>(Func<T> action)
    {
        lock (Gate)
        {
            return action();
        }
    }

    /// <summary>任务内状态改动的串行点。</summary>
    internal Lock Gate { get; } = new();

    /// <summary>注入时钟。</summary>
    internal TimeProvider Time => _time;

    /// <summary>在任务锁下追加一条记录条目，返回它在任务记录中的位置。</summary>
    internal int AppendRecordEntry(ProcessRecordEntry entry)
    {
        lock (Gate)
        {
            _recordEntries.Add(entry);

            return _recordEntries.Count - 1;
        }
    }

    /// <summary>在任务锁下追加一段连续文本，与末尾同执行同格式同标签条目合并。</summary>
    internal ProcessRecordChange AppendContentEntry(
        ExecutionId execution,
        string format,
        string label,
        string delta)
    {
        lock (Gate)
        {
            for (int index = _recordEntries.Count - 1; index >= 0; index--)
            {
                ProcessRecordEntry existing = _recordEntries[index];
                if (existing.Execution != execution)
                {
                    continue;
                }

                if (existing.Format != format
                    || existing.Label != label
                    || existing.Text.Length + delta.Length > 4096)
                {
                    break;
                }

                ProcessRecordEntry merged = existing with { Text = existing.Text + delta };
                _recordEntries[index] = merged;

                return new ProcessRecordChange(Id, index, merged, delta, false);
            }

            ProcessRecordEntry entry = new(
                _time.GetUtcNow(),
                ProcessRecordLevel.Information,
                format,
                label,
                delta,
                string.Empty,
                execution);
            _recordEntries.Add(entry);

            return new ProcessRecordChange(Id, _recordEntries.Count - 1, entry, delta, true);
        }
    }

    /// <summary>在任务锁下把指定位置的记录条目替换为合并后的条目。</summary>
    internal ProcessRecordEntry UpdateRecordEntry(int index, ProcessRecordEntry entry)
    {
        lock (Gate)
        {
            _recordEntries[index] = entry;
        }

        return entry;
    }

    /// <summary>转交一条记录变化，订阅者只做投递。</summary>
    internal void NotifyRecordChanged(ProcessRecordChange change) => Registry.ReportRecordChanged(change);

    /// <summary>按最小间隔通知任务状态变化。</summary>
    internal void NotifyChangedThrottled()
    {
        lock (_changeNotificationGate)
        {
            DateTimeOffset now = _time.GetUtcNow();
            if (now - _lastChangedNotification < TimeSpan.FromMilliseconds(50))
            {
                return;
            }

            _lastChangedNotification = now;
        }

        NotifyChanged();
    }

    /// <inheritdoc/>
    Lock ITaskFlowContext.Gate => Gate;

    private event Action<IExecution>? ExecutionSettled;

    /// <summary>执行收口后的通知，回答等待方借此取回本轮产出。要求持有 <see cref="Gate"/> 触发。</summary>
    void ITaskFlowContext.NotifyExecutionSettled(IExecution execution) =>
        ExecutionSettled?.Invoke(execution);

    /// <summary>订阅执行收口通知，返回解除订阅的委托。</summary>
    public Action SubscribeExecutionSettled(Action<IExecution> handler)
    {
        ExecutionSettled += handler;

        return () => ExecutionSettled -= handler;
    }

    /// <summary>任务的全部执行，按提交顺序。对外给出不可变快照，读取不需要 <see cref="Gate"/>。</summary>
    public IReadOnlyList<IExecution> Executions => _executionsSnapshot;

    /// <summary>任务标题，创建时按输入与流程名推导，可由宿主改写。</summary>
    public string Title
    {
        get
        {
            lock (Gate)
            {
                return _title;
            }
        }

        internal set
        {
            lock (Gate)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    _title = TaskTitle.Shorten(value);
                    NotifyChanged();
                }
            }
        }
    }

    /// <summary>任务的整体状态，由控制状态、步骤状态与在跑的执行汇总得出。</summary>
    public TaskState State
    {
        get
        {
            lock (Gate)
            {
                return Summarize();
            }
        }
    }

    /// <summary>任务的控制状态。</summary>
    public TaskLifecycle Lifecycle
    {
        get
        {
            lock (Gate)
            {
                return _lifecycle;
            }
        }
    }

    /// <summary>要求持有 <see cref="Gate"/>。控制状态优先于执行与步骤状态。</summary>
    private TaskState Summarize()
    {
        if (_lifecycle == TaskLifecycle.Terminated)
        {
            return TaskState.Terminated;
        }

        if (_lifecycle == TaskLifecycle.Paused)
        {
            return TaskState.Paused;
        }

        if (_completed)
        {
            return TaskState.Done;
        }

        if (_executions.Any(execution => execution.IsLive))
        {
            return TaskState.Running;
        }

        if (Control?.HasBlocked == true)
        {
            return TaskState.Blocked;
        }

        return Control?.HasWork == true ? TaskState.Running : TaskState.Done;
    }

    /// <summary>任务控制代次，暂停、恢复与收口暂停都会推进。</summary>
    int ITaskFlowContext.ControlVersion => _controlVersion;

    /// <summary>任务域是否在可恢复的中断收口时暂停任务。</summary>
    internal bool PauseOnRestore => Registry.PauseOnRestore;

    /// <summary>任务域是否在可恢复的中断收口时暂停任务。</summary>
    bool ITaskFlowContext.PauseOnRestore => PauseOnRestore;

    /// <summary>任务的记录条目快照，按发生顺序。</summary>
    public IReadOnlyList<ProcessRecordEntry> RecordEntries
    {
        get
        {
            lock (Gate)
            {
                return [.. _recordEntries];
            }
        }
    }

    /// <summary>任务记录中属于指定执行的条目快照，按发生顺序。</summary>
    internal IReadOnlyList<ProcessRecordEntry> RecordEntriesOf(ExecutionId execution)
    {
        lock (Gate)
        {
            return [.. _recordEntries.Where(entry => entry.Execution == execution)];
        }
    }

    /// <summary>此刻等待外部输入的步骤。等待由任务域的输入登记给出。</summary>
    IReadOnlyList<FlowPendingStep> ITaskFlowView.Pending =>
        Registry.Input?.Pending(Id) ?? [];

    /// <summary>建立绑定到一次执行的记录写入口。</summary>
    internal IProcessRecordWriter CreateRecordWriter(ExecutionId id) =>
        new TaskProcessRecordWriter(this, id);

    /// <summary>追加一条信息记录。</summary>
    void ITaskFlowContext.AppendInfo(string text) =>
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", text);

    /// <summary>追加一条错误记录。</summary>
    void ITaskFlowContext.AppendError(string text) =>
        AppendRecord(ProcessRecordLevel.Error, TaskRecordFormats.Error, "错误", text);

    /// <summary>追加一条任务级记录，只记录不即时呈现。</summary>
    private void AppendRecord(ProcessRecordLevel level, string format, string label, string text)
    {
        AppendRecordEntry(new ProcessRecordEntry(_time.GetUtcNow(), level, format, label, text));
        NotifyChanged();
    }

    /// <summary>上报一条执行事件。</summary>
    void ITaskFlowContext.Report(ExecutionNotice notice) => Registry.Report(notice);

    /// <summary>可恢复的中断收口后暂停任务，只停止新的调度，不中断在跑的执行。</summary>
    void ITaskFlowContext.PauseForRestore()
    {
        if (_completed || _lifecycle != TaskLifecycle.Active)
        {
            return;
        }

        _lifecycle = TaskLifecycle.Paused;
        _controlVersion++;
        _lastActivityAt = _time.GetUtcNow();
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "可恢复的中断已收口，任务暂停等待恢复。");
        NotifyChanged();
    }

    /// <summary>加载未完成任务后进入暂停态，只在任务仍为推进状态时生效。要求持有 <see cref="Gate"/>。</summary>
    internal void PauseOnLoad()
    {
        if (_completed || _lifecycle != TaskLifecycle.Active)
        {
            return;
        }

        _lifecycle = TaskLifecycle.Paused;
        _controlVersion++;
        _lastActivityAt = _time.GetUtcNow();
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "从存档恢复为暂停，等待恢复。");
        NotifyChanged();
    }

    /// <summary>暂停任务：不再启动新的执行，等待中的在跑执行由推进器中断。</summary>
    internal ErrorOr<Success> Pause()
    {
        if (_lifecycle == TaskLifecycle.Terminated)
        {
            return [TaskErrors.Terminated(Id)];
        }

        if (_lifecycle == TaskLifecycle.Paused)
        {
            return [TaskErrors.AlreadyPaused(Id)];
        }

        if (_completed)
        {
            return [TaskErrors.DoneCannotPause(Id)];
        }

        _lifecycle = TaskLifecycle.Paused;
        _controlVersion++;
        _lastActivityAt = _time.GetUtcNow();
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "任务暂停。");
        NotifyChanged();

        return Result.Success;
    }

    /// <inheritdoc/>
    ErrorOr<Success> ITaskFlowContext.Pause() => Pause();

    /// <summary>恢复暂停的任务，之后由推进器重新取待处理步骤。</summary>
    internal ErrorOr<Success> Resume()
    {
        if (_lifecycle == TaskLifecycle.Terminated)
        {
            return [TaskErrors.Terminated(Id)];
        }

        if (_lifecycle == TaskLifecycle.Active)
        {
            return [TaskErrors.NotPaused(Id)];
        }

        _lifecycle = TaskLifecycle.Active;
        _controlVersion++;
        _lastActivityAt = _time.GetUtcNow();
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "任务恢复推进。");
        NotifyChanged();

        return Result.Success;
    }

    /// <inheritdoc/>
    ErrorOr<Success> ITaskFlowContext.ResumeTask() => Resume();

    /// <summary>终止任务：在跑的执行一并中断。要求持有 <see cref="Gate"/>。</summary>
    internal ErrorOr<Success> Terminate()
    {
        if (_lifecycle == TaskLifecycle.Terminated)
        {
            return [TaskErrors.Terminated(Id)];
        }

        if (_completed)
        {
            return [TaskErrors.DoneCannotTerminate(Id)];
        }

        _lifecycle = TaskLifecycle.Terminated;
        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", "任务终止。");

        foreach (IExecution execution in _executions.Where(execution => execution.IsLive))
        {
            _executionRuntime.Interrupt(execution, "任务终止。");
        }

        _lastActivityAt = _time.GetUtcNow();
        NotifyChanged();

        return Result.Success;
    }

    /// <inheritdoc/>
    ErrorOr<Success> ITaskFlowContext.Terminate() => Terminate();

    /// <summary>记下一个执行。要求持有 <see cref="Gate"/>。</summary>
    internal void AttachExecution(IExecution execution)
    {
        _executions.Add(execution);
        _executionsSnapshot = [.. _executions];
        _lastActivityAt = _time.GetUtcNow();
        execution.Started += () => OnExecutionStarted(execution);
        if (execution is IProcessRecordAttachable attachable)
        {
            attachable.AttachRecordWriter(CreateRecordWriter(execution.Id));
        }

        AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", $"执行 {execution.Id.Value} 创建。");
        execution.Changed += NotifyChanged;
        ExecutionAttached?.Invoke(execution);
    }

    /// <inheritdoc/>
    void ITaskFlowContext.AttachExecution(IExecution execution) => AttachExecution(execution);

    /// <summary>执行真正进入运行态时记一次执行尝试。</summary>
    private void OnExecutionStarted(IExecution execution)
    {
        lock (Gate)
        {
            _lastActivityAt = _time.GetUtcNow();
            AppendRecord(ProcessRecordLevel.Information, TaskRecordFormats.Info, "信息", $"执行 {execution.Id.Value} 开始。");
            NotifyChanged();
        }
    }

    private event Action<IExecution>? ExecutionAttached;

    /// <summary>订阅新执行启动的通知，回答等待方借此挂上流式观察。要求持有 <see cref="Gate"/> 触发。</summary>
    public Action SubscribeExecutionAttached(Action<IExecution> handler)
    {
        ExecutionAttached += handler;

        return () => ExecutionAttached -= handler;
    }

    /// <summary>记一次任务活动。</summary>
    void ITaskFlowContext.Touch() => _lastActivityAt = _time.GetUtcNow();

    /// <summary>当前状态的只读快照，含流程视图、过程记录与执行列表。</summary>
    public TaskSnapshot Snapshot()
    {
        lock (Gate)
        {
            return TaskSnapshotFactory.Create(
                this,
                _provider.Presentation.CaptureView(this),
                StartTexts);
        }
    }

    /// <summary>当前任务的列表概要，不生成执行与过程记录快照。</summary>
    public TaskSummary Summary()
    {
        lock (Gate)
        {
            return TaskSnapshotFactory.Summary(this, _provider.Presentation.CaptureView(this));
        }
    }

    /// <summary>捕获任务存档。要求持有 <see cref="Gate"/>。</summary>
    internal TaskRecord CaptureRecord()
    {
        FlowRecord flow = _provider.Records.CaptureRecord(this);

        return new TaskRecord(
            new TaskIdentity(Id, Title, _createdAt, _lastActivityAt),
            _time.GetUtcNow(),
            _lifecycle,
            _completed,
            [.. _recordEntries],
            flow,
            [.. Executions.Select(execution => execution.Snapshot().CaptureRecord())]);
    }
}