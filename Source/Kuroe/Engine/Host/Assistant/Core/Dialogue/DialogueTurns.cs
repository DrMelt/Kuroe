using ErrorOr;
using Kuroe.Host.Composition.Pending;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>会话轮次：同一会话同一时刻只允许一轮，轮次结束给出通知。</summary>
internal sealed class DialogueTurns(TaskRegistry registry, DialogueRound rounds)
{
    private const int IdleWaitAttempts = 250;
    private static readonly TimeSpan IdleWaitInterval = TimeSpan.FromMilliseconds(20);

    private readonly Lock _gate = new();
    private readonly HashSet<TaskId> _running = [];

    /// <summary>一轮结束触发。</summary>
    internal event Action<DialogueTurnNotice>? Completed;

    /// <summary>一轮输入被接受并确认可以开始时触发，早于本轮执行。</summary>
    internal event Action<DialogueTurnInput>? InputAccepted;

    /// <summary>会话是否有一轮没有收口。</summary>
    internal bool IsRunning(TaskId id)
    {
        lock (_gate)
        {
            return _running.Contains(id);
        }
    }

    /// <summary>会话是否忙：有一轮没有收口，或还有执行在跑。</summary>
    internal bool IsBusy(TaskId id) =>
        IsRunning(id) || (registry.Find(id) is { IsError: false } found && IsLive(found.Value));

    /// <summary>把一轮输入交给会话并等本轮收口。会话正在执行时拒绝，不排队。</summary>
    internal async Task<ErrorOr<Success>> SendAsync(
        WorkTask task,
        string input)
    {
        ErrorOr<Success> begun = Begin(task, input);
        if (begun.IsError)
        {
            return begun.ErrorsOrEmptyList;
        }

        return await RunAsync(task, input).ConfigureAwait(false);
    }

    /// <summary>把一轮输入交给会话，接受后立即返回；轮次在后台继续，结束给出通知。会话正在执行时拒绝，不排队。</summary>
    internal ErrorOr<Success> Start(
        WorkTask task,
        string input)
    {
        ErrorOr<Success> begun = Begin(task, input);
        if (begun.IsError)
        {
            return begun;
        }

        _ = RunInBackgroundAsync(task, input);

        return Result.Success;
    }

    /// <summary>等会话既没有轮次也没有在跑的执行，超时视为仍未空闲。</summary>
    internal async Task<bool> WaitIdleAsync(WorkTask task, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < IdleWaitAttempts; attempt++)
        {
            if (IsIdle(task))
            {
                return true;
            }

            await Task.Delay(IdleWaitInterval, cancellationToken).ConfigureAwait(false);
        }

        return IsIdle(task);
    }

    /// <summary>占用会话的轮次名额并确认可以开始，失败时释放名额。</summary>
    private ErrorOr<Success> Begin(WorkTask task, string input)
    {
        if (!TryStart(task.Id))
        {
            return [DialogueErrors.Busy(task.Id)];
        }

        if (IsLive(task))
        {
            End(task.Id);

            return [DialogueErrors.Busy(task.Id)];
        }

        if (!string.IsNullOrWhiteSpace(input))
        {
            try
            {
                InputAccepted?.Invoke(new DialogueTurnInput(task.Id, input));
            }
            catch
            {
                End(task.Id);

                throw;
            }
        }

        return Result.Success;
    }

    /// <summary>等本轮收口并给出结束通知，异常交回调用方。</summary>
    private async Task<ErrorOr<Success>> RunAsync(WorkTask task, string input)
    {
        ErrorOr<Success> outcome;
        try
        {
            outcome = await rounds.AskAsync(task.Id, input).ConfigureAwait(false);
        }
        finally
        {
            End(task.Id);
        }

        Notify(task.Id, outcome);

        return outcome;
    }

    /// <summary>后台执行本轮并在结束后给出通知，异常折成本轮失败原因，不留在后台任务里。</summary>
    private async Task RunInBackgroundAsync(WorkTask task, string input)
    {
        ErrorOr<Success> outcome;
        try
        {
            outcome = await rounds.AskAsync(task.Id, input).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            outcome = [PendingErrors.RoundFailed([ex.Message])];
        }
        finally
        {
            End(task.Id);
        }

        try
        {
            Notify(task.Id, outcome);
        }
        catch (Exception)
        {
            // 后台轮次已收口，订阅方抛出异常不能再交给未观察的后台任务。
        }
    }

    private void Notify(TaskId id, ErrorOr<Success> outcome) =>
        Completed?.Invoke(new DialogueTurnNotice(
            id,
            outcome.IsError ? outcome.ErrorsOrEmptyList : []));

    private bool TryStart(TaskId id)
    {
        lock (_gate)
        {
            return _running.Add(id);
        }
    }

    private void End(TaskId id)
    {
        lock (_gate)
        {
            _running.Remove(id);
        }
    }

    private bool IsIdle(WorkTask task) => !IsRunning(task.Id) && !IsLive(task);

    private static bool IsLive(WorkTask task) =>
        task.UnderLock(() => task.Executions.Any(execution => execution.IsLive));
}