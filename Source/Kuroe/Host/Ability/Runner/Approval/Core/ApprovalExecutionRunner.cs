using ErrorOr;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Approval;

/// <summary>审批运行器：登记等待批准，收到批准后按停驻输入直接产出的同名输出端口。</summary>
internal sealed class ApprovalExecutionRunner(
    IInputChannel channel,
    ApprovalExecutionParameters parameters,
    IExecutionRequestEntry requests,
    TimeProvider time) : IExecutionRunner
{
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionDataSource _data = new(ApprovalExecutionReports.Executor);
    private readonly TimeProvider _time = time;

    /// <inheritdoc/>
    public ExecutorIdentity Executor => _data.Executor;

    /// <inheritdoc/>
    public ExecutionData Data => _data.Data;

    /// <inheritdoc/>
    public event Action? DataChanged
    {
        add => _data.DataChanged += value;
        remove => _data.DataChanged -= value;
    }

    /// <inheritdoc/>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        ExecutionRequest request = _requests.Request;
        TaskId task = new(request.Owner.Value);
        FlowStepPath step = parameters.Step;

        DateTimeOffset startedAt = _time.GetUtcNow();
        Publish(ExecutionReportPhase.Started, approved: false, outputPorts: 0, waited: null, detail: null);

        TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Accept(task, step, FlowPendingKind.Approve, parameters.Question, text => received.TrySetResult(text));

        try
        {
            await received.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            List<ExecutionOutputValue> outputs = Outputs(request);
            _requests.ReportProgress("已批准。");
            Publish(
                ExecutionReportPhase.Succeeded,
                approved: true,
                outputPorts: outputs.Count,
                _time.GetUtcNow() - startedAt,
                detail: null);

            return ExecutionOutput.FromPorts(outputs);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            channel.Decline(task, step);
            Publish(
                ExecutionReportPhase.Interrupted,
                approved: false,
                outputPorts: 0,
                waited: _time.GetUtcNow() - startedAt,
                detail: "执行被中断。");
            throw;
        }
        catch (Exception ex)
        {
            channel.Decline(task, step);
            Publish(
                ExecutionReportPhase.Failed,
                approved: false,
                outputPorts: 0,
                _time.GetUtcNow() - startedAt,
                ex.Message);
            throw;
        }
    }

    /// <summary>写出当前报告，报告变化经执行变更通知转给订阅者。</summary>
    private void Publish(
        ExecutionReportPhase phase,
        bool approved,
        int outputPorts,
        TimeSpan? waited,
        string? detail) =>
        _data.PublishReport(ApprovalReportCodec.Encode(new ApprovalExecutionReportPayload(
            phase,
            parameters.Step.Value,
            parameters.Question,
            approved,
            outputPorts,
            waited,
            detail)));

    /// <summary>把停驻输入按同名执行器端口交回，Context 端口保留内容段与来源。</summary>
    private static List<ExecutionOutputValue> Outputs(ExecutionRequest request)
    {
        List<ExecutionOutputValue> outputs = [];
        foreach (ExecutionOutputPort port in request.OutputPorts
            .Where(port => port.Origin == ExecutionOutputOrigin.Executor))
        {
            ExecutionInputValue[] inputs =
            [
                .. request.Inputs.Where(input => input.Port == port.Name),
            ];
            List<ExecutionValuePart> parts = port.Kind == ExecutionPortKind.Signal
                ? []
                : Parts(inputs);
            string text = string.Join("\n\n", parts.Select(part => part.Text).Where(value => value.Length > 0));

            outputs.Add(new ExecutionOutputValue(
                port.Name,
                port.Kind == ExecutionPortKind.Signal ? null : text)
            {
                Parts = parts,
            });
        }

        return outputs;
    }

    private static List<ExecutionValuePart> Parts(IEnumerable<ExecutionInputValue> inputs)
    {
        List<ExecutionValuePart> parts = [];
        foreach (ExecutionInputValue input in inputs)
        {
            if (input.Parts.Count > 0)
            {
                parts.AddRange(input.Parts);
            }
            else if (input.Text.Length > 0)
            {
                parts.Add(new ExecutionValuePart(input.Text, input.Source, input.SourceKey));
            }
        }

        return parts;
    }
}