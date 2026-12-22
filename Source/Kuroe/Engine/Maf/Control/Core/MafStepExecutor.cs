using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Maf.Control;

/// <summary>MAF 步骤运行时看到的流程控制：是否停止推进与中断上报。</summary>
internal interface IMafStepRunControl
{
    /// <summary>流程是否已停止推进。</summary>
    bool Halted { get; }

    /// <summary>上报步骤被中断。</summary>
    void Interrupt(string reason);
}

/// <summary>MAF 步骤的执行桥接：一次步骤运行对应一次 Kuroe 执行，产出作为消息交给下游。</summary>
internal sealed class MafStepExecutor(
    ITaskFlowContext task,
    ITaskExecutionGateway gateway,
    MafStep step,
    string flowModel,
    IMafStepRunControl control)
{
    /// <summary>执行一次步骤，把交回的端口作为上游产出交给下游。</summary>
    internal async ValueTask<MafStepRunResult> HandleAsync(
        IReadOnlyList<MafStepInput> inputs,
        int attempt,
        CancellationToken cancellationToken)
    {
        if (control.Halted)
        {
            return MafStepRunResult.Interrupted();
        }

        string model = ModelOf(inputs);
        ExecutionRequest request = Request(inputs, step.InvocationFactory.Executor);
        ExecutionParameterContext context = new(
            request.Owner,
            request.Step,
            attempt,
            1,
            request.InputPorts,
            request.Inputs,
            OutputPorts(),
            model);
        ErrorOr<ExecutionInvocation> invocation = step.InvocationFactory.Create(step.Id, model, context);
        if (invocation.IsError)
        {
            return MafStepRunResult.Failed(invocation.FirstError.Description);
        }

        IExecutionRestorer? restorer = invocation.Value.Factory as IExecutionRestorer;
        IExecution? source = RestoreSource(restorer);
        PreparedExecutionRestore? prepared = null;
        if (source?.Data is { } sourceData
            && restorer?.RestorePayload(sourceData) is { } restoreData)
        {
            try
            {
                ErrorOr<PreparedExecutionRestore> restore = gateway.PrepareRestore(
                    new ExecutionRestoreContext(
                        source.Id,
                        request,
                        invocation.Value,
                        restoreData,
                        source.Snapshot().Contract));
                if (!restore.IsError)
                {
                    prepared = restore.Value;
                }
            }
            catch (Exception)
            {
                prepared = null;
            }
        }

        IExecution execution = gateway.Open(task, request);
        lock (task.Gate)
        {
            task.AttachExecution(execution);
        }

        using CancellationTokenRegistration registration = cancellationToken.Register(
            () => gateway.Interrupt(execution, "MAF 流程取消。"));

        ErrorOr<Success> run = prepared is not null && source is not null
            ? await gateway.RunRestoreAsync(execution, source, prepared).ConfigureAwait(false)
            : await gateway.RunAsync(execution, invocation.Value).ConfigureAwait(false);

        ExecutionSnapshot snapshot = execution.Snapshot();
        if (snapshot.State == ExecutionState.Interrupted)
        {
            string reason = snapshot.Failures.Count > 0 ? snapshot.Failures[0].Message : "执行被中断。";
            control.Interrupt(reason);

            return MafStepRunResult.Interrupted();
        }

        if (snapshot.State != ExecutionState.Succeeded)
        {
            string reason = "执行未收口。";
            if (snapshot.Failures.Count > 0)
            {
                reason = snapshot.Failures[0].Message;
            }
            else if (run.IsError)
            {
                reason = run.FirstError.Description;
            }

            return MafStepRunResult.Failed(reason);
        }

        return MafStepRunResult.Completed(Output(snapshot));
    }

    /// <summary>该步骤最近一次执行链中带恢复载荷的可恢复执行，没有时为空。</summary>
    private IExecution? RestoreSource(IExecutionRestorer? restorer)
    {
        IExecution? candidate = task.Executions.LastOrDefault(execution =>
            execution.Request.Step == step.ExecutionStepId);
        while (candidate is not null)
        {
            if (candidate.State is not (ExecutionState.Interrupted or ExecutionState.Failed))
            {
                return null;
            }

            if (restorer?.RestorePayload(candidate.Data) is not null)
            {
                return candidate;
            }

            candidate = candidate.ContinuedFrom is { } previous
                ? task.Executions.FirstOrDefault(execution => execution.Id == previous)
                : null;
        }

        return null;
    }

    /// <summary>本次执行使用的模型：取步骤模型端口输入，缺少时回落到流程级模型。</summary>
    private string ModelOf(IReadOnlyList<MafStepInput> inputs)
    {
        if (step.ModelPort is not { } modelPort)
        {
            return flowModel;
        }

        foreach (MafStepInput input in inputs)
        {
            if (input.Port == modelPort && input.Text.Length > 0)
            {
                return input.Text;
            }
        }

        return flowModel;
    }

    /// <summary>本次执行声明的输出端口：只取可执行端口，固定常量端口由装配期给值，不进入执行请求与执行参数。</summary>
    private IReadOnlyList<ExecutionOutputPort> OutputPorts() =>
        [.. step.OutputPorts().ExecutablePorts().Select(MafExecutionPorts.Output)];

    /// <summary>本次执行的请求：步骤输入端口保留说明，实际输入作为内容，步骤输出端口要求交回。</summary>
    private ExecutionRequest Request(IReadOnlyList<MafStepInput> inputs, ExecutorIdentity executor)
    {
        IReadOnlyList<MafStepInput> ordered = Ordered(inputs);
        ExecutionOwnerId owner = new(task.Id.Value);
        IReadOnlyList<ExecutionInputPort> ports = [.. step.InputPorts.Select(MafExecutionPorts.Input)];
        IReadOnlyList<ExecutionInputValue> values =
        [
            .. ordered.Select(input => new ExecutionInputValue(
                new ExecutionPortName(input.Port.Value),
                input.Text,
                SourceText(input),
                RecordKey(input))
            {
                Parts =
                [
                    .. input.Context.Select(context => new ExecutionValuePart(
                        context.Text,
                        context.Source,
                        context.Source)),
                ],
            }),
        ];

        return new ExecutionRequest(
            owner,
            step.ExecutionStepId,
            executor,
            ports,
            values,
            OutputPorts())
        {
            Rules = step.Rules,
        };
    }

    /// <summary>执行内容的输入顺序：Context 置于最前，其余按装配顺序。</summary>
    private static IReadOnlyList<MafStepInput> Ordered(IReadOnlyList<MafStepInput> inputs) =>
        [.. inputs
            .OrderBy(input => input.Kind == ExecutionPortKind.Context ? 0 : 1)
            .ThenBy(input => input.Order)];

    /// <summary>输入取用的来源描述，Context 输入合并内容来源，未给出时按上游端口给出。</summary>
    private static string? SourceText(MafStepInput input)
    {
        if (input.Kind == ExecutionPortKind.Context && input.Context.Count > 0)
        {
            string[] sources = [.. input.Context.Select(value => value.Source).OfType<string>().Distinct()];
            if (sources.Length > 0)
            {
                return string.Join("；", sources);
            }
        }

        return input.Source ?? (input.UpstreamNode is { } upstream
            ? MafRecordSources.Display(new MafStepOutput(upstream, input.UpstreamPort ?? input.Port, input.Text))
            : null);
    }

    /// <summary>输入取用的记录标识，未给出时按上游端口给出。</summary>
    private static string? RecordKey(MafStepInput input) =>
        input.SourceKey ?? (input.UpstreamNode is { } upstream
            ? MafRecordSources.Write(new MafStepOutput(upstream, input.UpstreamPort ?? input.Port, input.Text))
            : null);

    /// <summary>本次执行的最终产出映射为步骤消息。缺失端口不补值、不补触发。</summary>
    private MafStepMessage Output(ExecutionSnapshot snapshot)
    {
        if (snapshot.Output is not { Kind: ExecutionOutputKind.Ports } result)
        {
            throw new InvalidOperationException($"步骤 {step.Id} 没有合法的端口产出。");
        }

        List<MafStepOutput> outputs = [];
        foreach (ExecutionOutputValue value in result.Values)
        {
            PortName port = new(value.Port.Value);
            IReadOnlyList<MafContextValue> context = value.Parts.Count == 0
                ? []
                : [.. value.Parts.Select(part => new MafContextValue(port, part.Text, SourceOf(part)))];
            outputs.Add(new MafStepOutput(step.Id, port, value.Text ?? string.Empty)
            {
                Fires = value.Fires,
                Context = context,
            });
        }

        return new MafStepMessage(step.Id, outputs);
    }

    private static string SourceOf(ExecutionValuePart part)
    {
        if (part.Source is { Length: > 0 } source)
        {
            return source;
        }

        if (part.SourceKey is { Length: > 0 } key)
        {
            string display = MafRecordSources.Display(key);
            if (string.Equals(display, key, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"来源标识 {key} 无法解释。");
            }

            return display;
        }

        throw new InvalidOperationException("Context 内容段缺少来源。");
    }
}