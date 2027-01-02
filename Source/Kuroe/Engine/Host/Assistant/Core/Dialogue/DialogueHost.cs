using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>内置助手会话集合的管理层宿主：对外给出会话目录、轮次、历史与任务域生命周期。
/// 每个会话是一条独立任务，模型与语言在建立时固定，模式按会话切换。</summary>
public sealed class DialogueHost : IDisposable, IAsyncDisposable
{
    private readonly TaskActions _actions;
    private readonly TaskRegistry _registry;
    private readonly DialogueSessions _sessions;
    private readonly DialogueTurns _turns;
    private readonly DialogueHistoryReader _history;
    private readonly ITaskRestoreService? _restore;
    private int _restored;
    private int _closed;

    internal DialogueHost(
        TaskActions actions,
        TaskRegistry registry,
        DialogueSessions sessions,
        DialogueTurns turns,
        DialogueHistoryReader history,
        ITaskRestoreService? restore)
    {
        _actions = actions;
        _registry = registry;
        _sessions = sessions;
        _turns = turns;
        _history = history;
        _restore = restore;
        _turns.InputAccepted += input => InputSubmitted?.Invoke(input);
    }

    /// <summary>一轮后台对话结束触发。</summary>
    public event Action<DialogueTurnNotice>? TurnCompleted
    {
        add => _turns.Completed += value;
        remove => _turns.Completed -= value;
    }

    /// <summary>会话任务记录条目变化触发。</summary>
    public event Action<ProcessRecordChange>? RecordChanged
    {
        add => _registry.RecordChanged += value;
        remove => _registry.RecordChanged -= value;
    }

    /// <summary>一轮对话输入已建立触发，早于执行开始。可能在界面线程触发，处理方只投递。</summary>
    public event Action<DialogueTurnInput>? InputSubmitted;

    /// <summary>当前会话摘要，没有当前会话时为空。</summary>
    public DialogueSessionInfo? Active => _sessions.Active;

    /// <summary>全部会话，按最近活动排序。</summary>
    public IReadOnlyList<DialogueSessionInfo> Sessions => _sessions.List();

    /// <summary>恢复会话存档并选择最近的会话。没有持久化时返回空报告，重复调用只返回空报告。</summary>
    public TaskLoadReport Restore()
    {
        if (Interlocked.CompareExchange(ref _restored, 1, 0) != 0)
        {
            return EmptyLoad();
        }

        try
        {
            TaskLoadReport report = _restore?.Restore() ?? EmptyLoad();
            _sessions.SelectLatest();

            return report;
        }
        catch
        {
            Interlocked.Exchange(ref _restored, 0);
            throw;
        }
    }

    /// <summary>新建会话。模型与语言取当前全局配置，标题与模式可由调用方给出。</summary>
    public ErrorOr<DialogueSessionInfo> Create(string? title = null, DialogueMode? mode = null) =>
        _sessions.Create(title, mode);

    /// <summary>选择当前会话。</summary>
    public ErrorOr<Success> Select(TaskId id) => _sessions.Select(id);

    /// <summary>切换指定会话的模式，并把工具清单重置为该模式的默认白名单。下一轮执行按新工具面建立，不重建任务。</summary>
    public ErrorOr<Success> SelectMode(TaskId id, DialogueMode mode) => _sessions.SelectMode(id, mode);

    /// <summary>修改指定会话的工具清单。下一轮执行按新清单建立工具面，不重建任务，不同会话各自独立。</summary>
    public ErrorOr<Success> SelectTools(TaskId id, IReadOnlyList<ToolPath> tools) =>
        _sessions.SelectTools(id, tools);

    /// <summary>改会话标题。</summary>
    public ErrorOr<Success> Rename(TaskId id, string title) => _sessions.Rename(id, title);

    /// <summary>向指定会话发送一轮输入并等本轮收口。会话正在执行时拒绝，不排队。</summary>
    public async Task<ErrorOr<Success>> SendAsync(
        TaskId id,
        string input)
    {
        ErrorOr<WorkTask> found = _sessions.Find(id);
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        if (_turns.IsBusy(id))
        {
            return [DialogueErrors.Busy(id)];
        }

        _sessions.NameFromInput(found.Value, input);

        return await _turns.SendAsync(found.Value, input).ConfigureAwait(false);
    }

    /// <summary>向指定会话发送一轮输入，接受后立即返回；轮次在后台继续，结束经轮次事件给出。会话正在执行时拒绝，不排队。</summary>
    public ErrorOr<Success> Send(
        TaskId id,
        string input)
    {
        ErrorOr<WorkTask> found = _sessions.Find(id);
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        if (_turns.IsBusy(id))
        {
            return [DialogueErrors.Busy(id)];
        }

        _sessions.NameFromInput(found.Value, input);

        return _turns.Start(found.Value, input);
    }

    /// <summary>删除会话。运行中的任务先停止，等执行收口后移除任务、存档与租约。</summary>
    public Task<ErrorOr<Success>> DeleteAsync(TaskId id, CancellationToken cancellationToken = default) =>
        _sessions.DeleteAsync(id, cancellationToken);

    /// <summary>读取指定会话的任务快照，任务不存在时为空。供宿主展示运行中的记录。</summary>
    public TaskSnapshot? Snapshot(TaskId id) =>
        _registry.Find(id) is { IsError: false } found ? found.Value.Snapshot() : null;

    /// <summary>读取会话历史。基础历史取最后一次可读的会话载荷，基础轮次输入取执行输入端口，其后的执行作为尾部返回。</summary>
    public Task<ErrorOr<DialogueHistory>> ReadHistoryAsync(
        TaskId id,
        CancellationToken cancellationToken = default) =>
        _history.ReadAsync(id, cancellationToken);

    /// <summary>写出会话存档、释放租约并丢弃本域。不中断流程，共享流程运行期由进程级关闭先收口。</summary>
    public async Task CloseAsync()
    {
        if (Interlocked.CompareExchange(ref _closed, 1, 0) != 0)
        {
            return;
        }

        try
        {
            await _actions.CloseAsync().ConfigureAwait(false);
        }
        catch
        {
            Interlocked.Exchange(ref _closed, 0);
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => CloseAsync().GetAwaiter().GetResult();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await CloseAsync().ConfigureAwait(false);

    private static TaskLoadReport EmptyLoad() => new([], [], []);
}