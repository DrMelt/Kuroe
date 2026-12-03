using ErrorOr;
using Kuroe.Kernel.Input.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Runner.Approval;

/// <summary>审批运行器：登记等待批准，收到批准后按停驻输入直接产出的同名输出端口。</summary>
internal sealed class ApprovalExecutionRunner(
    IInputChannel channel,
    ApprovalExecutionParameters parameters,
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
        channel.Accept(task, step, FlowPendingKind.Approve, parameters.Question, text => received.TrySetResult(text));

        try
        {
            await received.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            _journal.ReportProgress("已批准。");

            return ExecutionOutput.FromPorts(Outputs(request));
        }
        catch (Exception)
        {
            channel.Decline(task, step);
            throw;
        }
    }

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
