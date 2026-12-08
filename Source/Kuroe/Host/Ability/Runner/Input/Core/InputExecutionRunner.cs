using ErrorOr;
using Kuroe.Kernel.Input.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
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
    private readonly TimeProvider _time = time;
    private readonly ExecutionReportSource _report = new(InputExecutionReports.Executor);

    /// <inheritdoc/>
    public IProcessJournal Journal => _journal;

    /// <inheritdoc/>
    public ExecutionReport Report => _report.Report;

    /// <summary>报告变化后触发。</summary>
    public event Action? ReportChanged
    {
        add => _report.ReportChanged += value;
        remove => _report.ReportChanged -= value;
    }

    /// <inheritdoc/>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        ExecutionRequest request = _requests.Request;
        TaskId task = new(request.Owner.Value);
        FlowStepPath step = parameters.Step;

        DateTimeOffset startedAt = _time.GetUtcNow();
        Publish(ExecutionReportPhase.Started, answered: false, answerChars: 0, waited: null, detail: null);

        TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Accept(task, step, FlowPendingKind.Input, parameters.Question, text => received.TrySetResult(text));

        try
        {
            string answer = await received.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            TimeSpan waited = _time.GetUtcNow() - startedAt;
            _journal.ReportProgress("已收到回答。");
            Publish(ExecutionReportPhase.Succeeded, answered: true, answerChars: answer.Length, waited, detail: null);

            return ExecutionOutput.FromPorts(Outputs(request, answer));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            channel.Decline(task, step);
            Publish(
                ExecutionReportPhase.Interrupted,
                answered: false,
                answerChars: 0,
                waited: _time.GetUtcNow() - startedAt,
                detail: "执行被中断。");
            throw;
        }
        catch (Exception ex)
        {
            channel.Decline(task, step);
            Publish(
                ExecutionReportPhase.Failed,
                answered: false,
                answerChars: 0,
                _time.GetUtcNow() - startedAt,
                ex.Message);
            throw;
        }
    }

    /// <summary>写出当前报告，报告变化经执行变更通知转给订阅者。</summary>
    private void Publish(
        ExecutionReportPhase phase,
        bool answered,
        int answerChars,
        TimeSpan? waited,
        string? detail) =>
        _report.Publish(InputReportCodec.Encode(new InputExecutionReportPayload(
            phase,
            parameters.Step.Value,
            parameters.Question,
            answered,
            answerChars,
            waited,
            detail)));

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