using ErrorOr;
using Kuroe.Kernel.Input.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Runner.Input;

/// <summary>输入运行器：登记等待回答，收到回答后按执行请求的执行器输出端口产出，空回答同样是已产出的空文本。</summary>
internal sealed class InputExecutionRunner(
    IInputChannel channel,
    InputExecutionParameters parameters,
    IExecutionRequestEntry requests,
    TimeProvider time) : IExecutionRunner
{
    private readonly ExecutionJournal _journal = new(time);
    private readonly IExecutionRequestEntry _requests = requests;

    /// <inheritdoc/>
    public IProcessJournal Journal => _journal;

    /// <inheritdoc/>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        ExecutionRequest request = _requests.Request;
        TaskId task = new(request.Owner.Value);
        FlowStepPath step = parameters.Step;

        TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Accept(task, step, FlowPendingKind.Input, parameters.Question, text => received.TrySetResult(text));

        try
        {
            string answer = await received.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            _journal.ReportProgress("已收到回答。");

            return ExecutionOutput.FromPorts(Outputs(request, answer));
        }
        catch (Exception)
        {
            channel.Decline(task, step);
            throw;
        }
    }

    /// <summary>把回答写入每个执行器输出端口：承载内容的端口写入回答，信号端口只给触发。</summary>
    private static List<ExecutionOutputValue> Outputs(ExecutionRequest request, string answer) =>
    [
        .. request.OutputPorts
            .Where(port => port.Origin == ExecutionOutputOrigin.Executor)
            .Select(port => new ExecutionOutputValue(
                port.Name,
                port.Kind == ExecutionPortKind.Signal ? null : answer)),
    ];
}