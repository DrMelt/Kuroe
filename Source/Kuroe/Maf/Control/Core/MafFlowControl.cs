using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Maf.Control;

/// <summary>一个任务的 MAF 流程控制：MAF 运行期决定步骤推进，Kuroe 执行核心承担每次运行。</summary>
internal sealed class MafFlowControl(
    ITaskFlowContext task,
    ITaskExecutionGateway gateway,
    MafFlowState state,
    ICheckpointIdSource ids) : IFlowControl
{
    private readonly MafFlowCheckpoints _checkpoints = new(task, state);
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly HashSet<MafNodeId> _activeSteps = [];
    private CancellationTokenSource? _cancel;
    private string? _interruptReason;
    private int _run;
    private bool _running;
    private bool _completed;
    private volatile bool _paused;
    private volatile bool _stopped;
    private volatile bool _failed;
    private volatile bool _interrupted;

    /// <summary>该任务的推进循环。</summary>
    public Task LoopTask { get; private set; } = Task.CompletedTask;

    /// <summary>终止、退出中断或流程走完且推进循环退出后完成。</summary>
    public Task Completion => _completion.Task;

    /// <summary>流程推进失败后停在阻塞。</summary>
    public bool HasBlocked => _failed;

    /// <summary>是否还有未完成的流程推进。</summary>
    public bool HasWork => !_failed && !_stopped && !_completed;

    /// <summary>MAF 流程由检查点与步骤重派恢复，不建立图式恢复计划。</summary>
    public bool HasRestores => false;

    /// <summary>启动推进循环。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    public void Start()
    {
        lock (task.Gate)
        {
            state.ResetForStart();
            _activeSteps.Clear();
            _paused = false;
            Launch();
        }
    }

    /// <summary>从存档恢复流程，任务保持暂停。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    public void Restore(FlowSeed seed)
    {
        lock (task.Gate)
        {
            state.PendingSteps.Clear();
            state.PendingSteps.AddRange(seed.Steps
                .Select(path => state.Definition.Find(path.Value))
                .OfType<MafStep>()
                .Select(step => step.Id));
            _activeSteps.Clear();
            _paused = true;
        }
    }

    /// <summary>暂停推进并中断在跑执行，保留检查点与已走完的步骤。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    public void Pause()
    {
        CancellationTokenSource? cancel;
        lock (task.Gate)
        {
            _paused = true;
            state.FreezeCheckpoint = true;
            RestoreActiveSteps();
            cancel = _cancel;
        }

        Cancel(cancel);
        InterruptLive("任务已暂停。");
    }

    /// <summary>恢复推进循环；MAF 流程没有可恢复的阻塞，<paramref name="continueRestores"/> 不参与。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    public void ResumeFlow(bool continueRestores = true)
    {
        lock (task.Gate)
        {
            _paused = false;
            Launch();
        }
    }

    /// <summary>终止任务并结束推进循环。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    public ErrorOr<Success> Terminate()
    {
        CancellationTokenSource? cancel;
        ErrorOr<Success> result;
        lock (task.Gate)
        {
            _stopped = true;
            cancel = _cancel;
            result = task.Terminate();
        }

        Cancel(cancel);
        CompleteWhenLoopEnds();

        return result;
    }

    /// <summary>尚未走完的步骤，供存档捕获。</summary>
    public FlowSeed CaptureSeed()
    {
        lock (task.Gate)
        {
            return new FlowSeed([.. state.PendingSteps.Select(step => step.ToPath())]);
        }
    }

    /// <summary>退出时中断推进，保留任务控制状态、检查点与待执行步骤。</summary>
    public void InterruptForShutdown()
    {
        CancellationTokenSource? cancel;
        lock (task.Gate)
        {
            _stopped = true;
            state.FreezeCheckpoint = true;
            RestoreActiveSteps();
            cancel = _cancel;
        }

        Cancel(cancel);
        InterruptLive("进程退出。");
        CompleteWhenLoopEnds();
    }

    /// <summary>把暂停或中断时在跑的步骤记回待执行步骤，并按执行记录校正集合，不依赖运行事件是否已消费。
    /// 事件可能落后于执行记录：未消费开始事件时步骤仍留在待执行里，已收口步骤也可能尚未被事件移出。
    /// 最近执行未收口或已中断时记入待执行，最近执行已成功或失败时移出待执行。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    private void RestoreActiveSteps()
    {
        foreach (MafStep step in state.Definition.Steps)
        {
            IExecution? last = task.Executions.LastOrDefault(execution =>
                execution.Request.Step == step.ExecutionStepId);
            if (last is null)
            {
                // 开始事件已消费但执行尚未建立的短暂窗口，按活动集合补齐。
                if (_activeSteps.Contains(step.Id) && !state.PendingSteps.Contains(step.Id))
                {
                    state.PendingSteps.Add(step.Id);
                }

                continue;
            }

            if (last.IsLive || last.State == ExecutionState.Interrupted)
            {
                if (!state.PendingSteps.Contains(step.Id))
                {
                    state.PendingSteps.Add(step.Id);
                }
            }
            else
            {
                state.PendingSteps.Remove(step.Id);
            }
        }

        _activeSteps.Clear();
    }

    /// <summary>中断在跑的执行。</summary>
    private void InterruptLive(string reason)
    {
        foreach (IExecution execution in task.Executions.Where(execution => execution.IsLive).ToArray())
        {
            gateway.Interrupt(execution, reason);
        }
    }

    /// <summary>在没有循环推进时启动一次推进循环。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    private void Launch()
    {
        if (_running || _stopped || _failed || _completed || _paused)
        {
            return;
        }

        _running = true;
        LoopTask = Task.Run(RunAsync, CancellationToken.None);
    }

    /// <summary>取消运行与事件流；暂停、终止与中断都在它之外收口运行。</summary>
    private static void Cancel(CancellationTokenSource? cancel)
    {
        try
        {
            cancel?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 推进循环已经释放取消源。
        }
    }

    /// <summary>释放已结束的运行；释放失败不影响任务状态。</summary>
    private static async Task DisposeRunAsync(IMafWorkflowRun? run)
    {
        if (run is null)
        {
            return;
        }

        try
        {
            await run.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // 运行已经终止，释放失败不影响任务状态。
        }
    }

    /// <summary>等推进循环退出后完成控制实例。</summary>
    private void CompleteWhenLoopEnds()
    {
        Task loop;
        lock (task.Gate)
        {
            loop = LoopTask;
        }

        _ = AwaitLoopAsync(loop);
    }

    private async Task AwaitLoopAsync(Task loop)
    {
        await loop.ConfigureAwait(false);
        _completion.TrySetResult();
    }

    /// <summary>推进循环：由 MAF 运行期驱动步骤，事件流结束视为流程走完。</summary>
    private async Task RunAsync()
    {
        using CancellationTokenSource cancel = new();
        int run;
        int startVersion;
        lock (task.Gate)
        {
            if (_stopped || _failed || _completed || _paused)
            {
                _running = false;
                return;
            }

            _interrupted = false;
            _interruptReason = null;
            state.FreezeCheckpoint = false;
            _activeSteps.Clear();
            run = ++_run;
            startVersion = task.ControlVersion;
            _cancel = cancel;
        }

        IMafWorkflowRun? runHandle = null;
        try
        {
            runHandle = await MafWorkflowRunner.StartAsync(
                state.Definition,
                step => Node(run, step),
                container => new MafContainerNode(container),
                task.Id.Value,
                _checkpoints,
                ids,
                cancel.Token).ConfigureAwait(false);

            await foreach (MafWorkflowEvent update in runHandle.WatchAsync(cancel.Token).ConfigureAwait(false))
            {
                Handle(run, update);
            }

            if (!IsCurrent(run))
            {
                return;
            }

            if (_interrupted)
            {
                SettleInterruption(run, startVersion);
            }
            else if (!_stopped && !_paused && !_failed && !cancel.IsCancellationRequested)
            {
                Complete(run);
            }
        }
        catch (OperationCanceledException)
        {
            // 暂停与终止取消运行属于正常路径。
            if (_interrupted && IsCurrent(run))
            {
                SettleInterruption(run, startVersion);
            }
        }
        catch (Exception ex)
        {
            if (!IsCurrent(run))
            {
                return;
            }

            if (_interrupted)
            {
                SettleInterruption(run, startVersion);
            }
            else if (!_stopped)
            {
                Fail(run, ex);
            }
        }
        finally
        {
            // 旧运行释放完成前保持推进循环占用，避免恢复启动的运行与旧运行重叠。
            await DisposeRunAsync(runHandle).ConfigureAwait(false);

            lock (task.Gate)
            {
                if (run == _run)
                {
                    _cancel = null;
                    _running = false;
                    Launch();
                    if (_completed || _stopped)
                    {
                        _completion.TrySetResult();
                    }
                }
            }
        }
    }

    /// <summary>该运行是否仍是当前推进循环。</summary>
    private bool IsCurrent(int run)
    {
        lock (task.Gate)
        {
            return run == _run;
        }
    }

    /// <summary>把一个步骤接到 Kuroe 执行网关，中断上报只对发起它的运行有效。</summary>
    private MafStepNode Node(int run, MafStep step) =>
        new(
            step,
            upstream => Inputs(step, upstream),
            (current, inputs, attempt, cancellationToken) =>
                new MafStepExecutor(task, gateway, current, state.Model, new RunControl(this, run))
                    .HandleAsync(inputs, attempt, cancellationToken));

    /// <summary>按当前上游产出装配步骤输入绑定。</summary>
    private IReadOnlyList<MafStepInput> Inputs(MafStep step, IReadOnlyList<MafStepOutput> upstream) =>
        step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId(task.Id.Value),
            step.Id,
            upstream,
            state.StartTexts.Texts,
            state.Model));

    /// <summary>流程是否已停止接收新的步骤运行。</summary>
    private bool Halted => _stopped || _paused || _interrupted;

    /// <summary>本次运行是否已被取消，取消后旧运行的事件不再改变状态。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
    private bool Stale => Halted || (_cancel?.IsCancellationRequested ?? false);

    /// <summary>本次运行是否已停止推进，过期的运行一律视为停止。</summary>
    private bool HaltedFor(int run)
    {
        lock (task.Gate)
        {
            return HaltedLocked(run);
        }
    }

    /// <summary>要求持有 <see cref="ITaskFlowContext.Gate"/>：本次运行是否已停止推进，取消已请求的运行也视为停止。</summary>
    private bool HaltedLocked(int run) => run != _run || Stale;

    /// <summary>步骤执行被中断：冻结检查点并停止当前运行，交给推进循环收口。暂停引起的中断不改变流程状态。</summary>
    private void Interrupt(int run, string reason)
    {
        CancellationTokenSource? cancel;
        lock (task.Gate)
        {
            if (run != _run || _stopped)
            {
                return;
            }

            state.FreezeCheckpoint = true;
            if (!_paused)
            {
                _interrupted = true;
                _interruptReason = reason;
                RestoreActiveSteps();
            }

            cancel = _cancel;
        }

        Cancel(cancel);
        task.NotifyChanged();
    }

    /// <summary>把中断上报与停止判定绑定到建立它的运行。</summary>
    private sealed class RunControl(MafFlowControl owner, int run) : IMafStepRunControl
    {
        /// <inheritdoc/>
        public bool Halted => owner.HaltedFor(run);

        /// <inheritdoc/>
        public void Interrupt(string reason) => owner.Interrupt(run, reason);
    }

    /// <summary>中断收口：控制动作发生在这次运行期间时保留推进，否则把任务停在可恢复阻塞。</summary>
    private void SettleInterruption(int run, int startVersion)
    {
        if (_stopped)
        {
            return;
        }

        lock (task.Gate)
        {
            if (run != _run || task.Lifecycle != TaskLifecycle.Active || task.ControlVersion != startVersion)
            {
                return;
            }

            _paused = true;
            task.PauseForRestore();
            task.AppendInfo($"MAF 步骤执行被中断，任务停在可恢复阻塞：{_interruptReason}");
        }

        task.NotifyChanged();
    }

    /// <summary>把运行事件落到任务过程记录与步骤状态。停止推进后的运行事件不再改变状态，避免回写暂停时保留的待执行步骤。</summary>
    private void Handle(int run, MafWorkflowEvent update)
    {
        switch (update)
        {
            case MafStepStarted started:
                lock (task.Gate)
                {
                    if (HaltedLocked(run))
                    {
                        return;
                    }

                    state.PendingSteps.Remove(started.Step.Id);
                    _activeSteps.Add(started.Step.Id);
                    task.AppendInfo($"MAF 步骤 {started.Step.Label} 开始，实例 {started.Instance}。");
                    task.Touch();
                }

                task.NotifyChanged();
                break;

            case MafStepCompleted completed:
                lock (task.Gate)
                {
                    if (HaltedLocked(run))
                    {
                        return;
                    }

                    _activeSteps.Remove(completed.Step.Id);
                    task.AppendInfo($"MAF 步骤 {completed.Step.Label} 完成，实例 {completed.Instance}。");
                    task.Touch();
                }

                task.NotifyChanged();
                break;

            case MafStepFailed failed:
                lock (task.Gate)
                {
                    if (HaltedLocked(run))
                    {
                        return;
                    }

                    _activeSteps.Remove(failed.Step.Id);
                    _failed = true;
                    task.AppendError($"MAF 步骤 {failed.Step.Label} 失败，实例 {failed.Instance}：{failed.Reason}");
                }

                task.NotifyChanged();
                break;

            case MafContainerPublished published:
                lock (task.Gate)
                {
                    if (HaltedLocked(run))
                    {
                        return;
                    }

                    int current = state.ContainerPublications.GetValueOrDefault(published.Container.Id);
                    state.ContainerPublications[published.Container.Id] = current + 1;
                    task.AppendInfo($"MAF 容器 {published.Container.Label} 发布，实例 {published.Instance}。");
                    task.Touch();
                }

                task.NotifyChanged();
                break;

            case MafContainerFailed failed:
                lock (task.Gate)
                {
                    if (HaltedLocked(run))
                    {
                        return;
                    }

                    _failed = true;
                    task.AppendError($"MAF 容器 {failed.Container.Label} 失败，实例 {failed.Instance}：{failed.Reason}");
                }

                task.NotifyChanged();
                break;

            case MafWorkflowFailed error:
                lock (task.Gate)
                {
                    if (HaltedLocked(run))
                    {
                        return;
                    }

                    _failed = true;
                    task.AppendError($"MAF 流程错误：{error.Reason}");
                }

                task.NotifyChanged();
                break;
        }
    }

    /// <summary>流程走完：清空待处理步骤并标记任务完成。</summary>
    private void Complete(int run)
    {
        lock (task.Gate)
        {
            if (run != _run)
            {
                return;
            }

            state.PendingSteps.Clear();
            _activeSteps.Clear();
            state.FreezeCheckpoint = false;
            _completed = true;
            if (task.State != TaskState.Terminated)
            {
                task.MarkCompleted();
                task.AppendInfo("MAF 流程走完。");
            }
        }

        task.NotifyChanged();
    }

    /// <summary>推进异常：记错误并让任务停在阻塞。</summary>
    private void Fail(int run, Exception exception)
    {
        lock (task.Gate)
        {
            if (run != _run || Halted)
            {
                return;
            }

            _failed = true;
            task.AppendError($"MAF 流程推进异常：{exception.Message}");
        }

        task.NotifyChanged();
    }
}
