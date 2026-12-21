using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Assistant.Dialogue.Flow;

/// <summary>对话流程控制：等待输入与每一轮回话执行。</summary>
internal sealed class DialogueFlowControl(
    ITaskFlowContext task,
    ITaskExecutionGateway gateway,
    IInputChannel inputs,
    IExecutionRunnerFactory runnerFactory,
    DialogueFlowState state) : IFlowControl
{
    private bool _awaiting = true;
    private string? _pendingInput;
    private IExecution? _live;
    private readonly IExecutionRunnerFactory _runnerFactory = runnerFactory;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc/>
    public Task LoopTask => Task.CompletedTask;

    /// <inheritdoc/>
    public Task Completion => _completion.Task;

    /// <inheritdoc/>
    public bool HasBlocked => false;

    /// <inheritdoc/>
    public bool HasWork => _awaiting || _pendingInput is not null || _live is not null;

    /// <inheritdoc/>
    public bool HasRestores => false;

    /// <inheritdoc/>
    public void Start() => Await();

    /// <inheritdoc/>
    public void Restore(FlowSeed seed)
    {
        if (seed.Steps.Count > 0)
        {
            Await();
        }
    }

    /// <inheritdoc/>
    public void Pause()
    {
        lock (task.Gate)
        {
            _awaiting = false;
            _pendingInput = null;
            inputs.Decline(task.Id, DialogueFlow.ReplyStep);
            if (_live is { IsLive: true } live)
            {
                gateway.Interrupt(live, "任务暂停。");
            }
        }
    }

    /// <inheritdoc/>
    public void ResumeFlow(bool continueRestores = true)
    {
        lock (task.Gate)
        {
            if (_live is not null)
            {
                _awaiting = false;
                inputs.Decline(task.Id, DialogueFlow.ReplyStep);
            }
            else
            {
                Await();
            }

            task.NotifyChanged();
        }
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Terminate()
    {
        lock (task.Gate)
        {
            _awaiting = false;
            _pendingInput = null;
            inputs.Decline(task.Id, DialogueFlow.ReplyStep);
            ErrorOr<Success> result = task.Terminate();
            _completion.TrySetResult();

            return result;
        }
    }

    /// <inheritdoc/>
    public FlowSeed CaptureSeed()
    {
        lock (task.Gate)
        {
            return _awaiting || _pendingInput is not null
                ? DialogueFlow.ReplySeed
                : FlowSeed.Empty;
        }
    }

    /// <inheritdoc/>
    public void InterruptForShutdown()
    {
        lock (task.Gate)
        {
            _awaiting = false;
            _pendingInput = null;
            inputs.Decline(task.Id, DialogueFlow.ReplyStep);
            if (_live is { IsLive: true } live)
            {
                gateway.Interrupt(live, "进程退出。");
            }

            _completion.TrySetResult();
        }
    }

    /// <summary>登记回话步骤等待外部输入。</summary>
    private void Await()
    {
        _awaiting = true;
        inputs.Accept(
            task.Id,
            DialogueFlow.ReplyStep,
            FlowPendingKind.Input,
            DialogueFlow.Question,
            Receive);
    }

    /// <summary>收下一次外部输入，交付返回后建立回话执行。</summary>
    private void Receive(string text)
    {
        _awaiting = false;
        _pendingInput = text;
        _ = Task.Run(ContinueWithInput, CancellationToken.None);
    }

    /// <summary>按已收到的输入建立回话执行。交付在任务 <see cref="ITaskFlowContext.Gate"/> 内完成，这里在 <see cref="ITaskFlowContext.Gate"/> 释放后进入。</summary>
    private void ContinueWithInput()
    {
        IExecution? execution;
        ExecutionInvocation invocation;
        lock (task.Gate)
        {
            if (_pendingInput is not { } input
                || _awaiting
                || _live is not null
                || task.Lifecycle != TaskLifecycle.Active)
            {
                return;
            }

            _pendingInput = null;
            execution = gateway.Open(task, Request(input));
            IExecution? previous = task.Executions.Count > 0 ? task.Executions[^1] : null;
            invocation = new ExecutionInvocation(
                new ExecutionStepId(DialogueFlow.ReplyLabel),
                DialogueFlow.Executor,
                _runnerFactory,
                state.Parameters.ToExecutionParameters(
                    state.Model,
                    previous?.Data.Restore,
                    task.Executions.Count + 1,
                    int.MaxValue));
            task.AttachExecution(execution);
            _live = execution;
        }

        _ = RunAsync(execution, invocation);
    }

    private ExecutionRequest Request(string text) =>
        new(
            new ExecutionOwnerId(task.Id.Value),
            new ExecutionStepId(DialogueFlow.ReplyLabel),
            DialogueFlow.Executor,
            [],
            [
                new ExecutionInputValue(new ExecutionPortName(DialogueFlow.InputPort.Value), text, null),
                new ExecutionInputValue(new ExecutionPortName(DialogueFlow.WorkspacePort.Value), state.Workspace, null),
            ],
            []);

    private async Task RunAsync(IExecution execution, ExecutionInvocation invocation)
    {
        await gateway.RunAsync(
            execution,
            invocation).ConfigureAwait(false);

        lock (task.Gate)
        {
            if (ReferenceEquals(_live, execution))
            {
                _live = null;
            }

            if (task.Lifecycle == TaskLifecycle.Active)
            {
                Await();
            }
            else
            {
                _awaiting = false;
                inputs.Decline(task.Id, DialogueFlow.ReplyStep);
            }

            task.NotifyExecutionSettled(execution);
            task.NotifyChanged();
        }
    }
}