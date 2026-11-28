using ErrorOr;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;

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
    internal async ValueTask<MafStepMessage> HandleAsync(
        IReadOnlyList<MafStepInput> inputs,
        CancellationToken cancellationToken)
    {
        if (control.Halted)
        {
            throw new InvalidOperationException($"步骤 {step.Id} 在流程停止后不再执行。");
        }

        ExecutionStepId stepId = step.ExecutionStepId;
        int attempt = task.Executions.Count(execution => execution.Request.Step == stepId) + 1;
        string model = ModelOf(inputs);
        ExecutionRequest request = Request(inputs);
        ExecutionParameterContext context = new(
            request.Owner,
            request.Step,
            attempt,
            1,
            request.InputPorts,
            request.Inputs,
            request.Texts,
            request.OutputPorts,
            model);
        ErrorOr<ExecutionInvocation> invocation = step.InvocationFactory.Create(step.Id, model, context);
        if (invocation.IsError)
        {
            throw new InvalidOperationException(invocation.FirstError.Description);
        }

        IExecution execution = gateway.Open(task, request);
        lock (task.Gate)
        {
            task.AttachExecution(execution);
        }

        using CancellationTokenRegistration registration = cancellationToken.Register(
            () => gateway.Interrupt(execution, "MAF 流程取消。"));

        ErrorOr<Success> run = await gateway.RunAsync(execution, invocation.Value).ConfigureAwait(false);

        ExecutionSnapshot snapshot = execution.Snapshot();
        if (snapshot.State == ExecutionState.Interrupted)
        {
            string reason = snapshot.Failures.Count > 0 ? snapshot.Failures[0] : "执行被中断。";
            control.Interrupt(reason);

            throw new InvalidOperationException($"步骤 {step.Id} 被中断：{reason}");
        }

        if (snapshot.State != ExecutionState.Succeeded)
        {
            string reason = "执行未收口。";
            if (snapshot.Failures.Count > 0)
            {
                reason = snapshot.Failures[0];
            }
            else if (run.IsError)
            {
                reason = run.FirstError.Description;
            }

            throw new InvalidOperationException($"步骤 {step.Id} 失败：{reason}");
        }

        return Output(snapshot, inputs);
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

    /// <summary>本次执行的请求：输入按端口聚合，步骤输出端口要求交回。</summary>
    private ExecutionRequest Request(IReadOnlyList<MafStepInput> inputs)
    {
        IReadOnlyList<MafStepInput> ordered = Ordered(inputs);
        ExecutionOwnerId owner = new(task.Id.Value);
        IReadOnlyList<ExecutionInputPort> ports =
        [
            .. ordered
                .GroupBy(input => input.Port)
                .Select(group =>
                {
                    MafStepInput first = group.First();

                    return new ExecutionInputPort(
                        new ExecutionPortName(first.Port.Value),
                        first.Kind,
                        first.Role,
                        group.Any(input => input.Required),
                        first.DefaultText);
                }),
        ];
        IReadOnlyList<ExecutionInputValue> values =
        [
            .. ordered
                .Where(input => input.Role == ExecutionPortRole.Content)
                .Select(input => new ExecutionInputValue(
                    new ExecutionPortName(input.Port.Value),
                    input.Text,
                    SourceText(input),
                    RecordKey(input))),
        ];
        IReadOnlyDictionary<ExecutionPortName, string> texts = ordered
            .Where(input => input.Role != ExecutionPortRole.Control)
            .GroupBy(input => input.Port)
            .ToDictionary(
                group => new ExecutionPortName(group.Key.Value),
                group => string.Join("\n\n", group.Select(input => input.Text).Where(text => text.Length > 0)));

        return new ExecutionRequest(
            owner,
            step.ExecutionStepId,
            ports,
            values,
            texts,
            [.. step.OutputPorts().Select(port => new ExecutionOutputPort(
                new ExecutionPortName(port.Name.Value),
                port.Kind,
                port.Required,
                port.Trigger))]);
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

    /// <summary>本次执行的产出作为下游消息。登记输出投影时由投影负责产出完整性，空集合表示本次不产生端口产出。</summary>
    private MafStepMessage Output(ExecutionSnapshot snapshot, IReadOnlyList<MafStepInput> inputs)
    {
        IReadOnlyList<MafStepOutput> outputs = step.OutputProjection is { } projection
            ? projection.Project(step, inputs, snapshot, [])
            : Outputs(snapshot, inputs);

        return new MafStepMessage(step.Id, outputs);
    }

    /// <summary>未登记输出投影时的产出：内容产出写入承载文本的端口，端口契约产出按交回值构造。</summary>
    private List<MafStepOutput> Outputs(ExecutionSnapshot snapshot, IReadOnlyList<MafStepInput> inputs)
    {
        List<MafStepOutput> values = snapshot.Output is { Kind: ExecutionOutputKind.Content } content
            ? ContentOutputs(content.Content, inputs)
            : ContractOutputs(snapshot, inputs);

        ValidateOutputs(values);

        return values;
    }

    /// <summary>内容产出的端口发布：文本端口取内容，Context 按输入透传，其余端口只发布放行。</summary>
    private List<MafStepOutput> ContentOutputs(string content, IReadOnlyList<MafStepInput> inputs)
    {
        List<MafStepOutput> values = [];
        foreach (MafOutputPort port in step.OutputPorts())
        {
            if (port.Kind == ExecutionPortKind.Context)
            {
                List<MafContextValue> context = ContextValues(inputs);
                values.Add(new MafStepOutput(step.Id, port.Name, ContextText(context))
                {
                    Context = context,
                });
                continue;
            }

            values.Add(new MafStepOutput(
                step.Id,
                port.Name,
                port.Kind == ExecutionPortKind.Text ? content : string.Empty));
        }

        return values;
    }

    /// <summary>端口契约产出的发布：Context 按输入透传，其余端口取交回值。</summary>
    private List<MafStepOutput> ContractOutputs(ExecutionSnapshot snapshot, IReadOnlyList<MafStepInput> inputs)
    {
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> outputs =
            snapshot.Contract.Outputs ?? new Dictionary<ExecutionPortName, ExecutionOutputValue>();
        List<MafStepOutput> values = [];
        foreach (MafOutputPort port in step.OutputPorts())
        {
            if (port.Kind == ExecutionPortKind.Context)
            {
                List<MafContextValue> context = ContextValues(inputs);
                values.Add(new MafStepOutput(step.Id, port.Name, ContextText(context))
                {
                    Context = context,
                });
                continue;
            }

            if (Output(outputs, port.Name) is not { } output)
            {
                continue;
            }

            values.Add(new MafStepOutput(step.Id, port.Name, output.Text ?? string.Empty)
            {
                Fires = output.Fires,
            });
        }

        return values;
    }

    /// <summary>必填输出端口缺失时本次执行不成立。</summary>
    private void ValidateOutputs(IReadOnlyList<MafStepOutput> outputs)
    {
        MafOutputPort? missing = step.OutputPorts().FirstOrDefault(port =>
            port.Required && outputs.All(output => output.Port != port.Name));
        if (missing is not null)
        {
            throw new InvalidOperationException($"步骤 {step.Id} 缺少必填输出端口 {missing.Name}。");
        }
    }

    /// <summary>Context 输出按全部内容输入透传，来源随内容保留。控制与配置输入不进入内容。</summary>
    private static List<MafContextValue> ContextValues(IReadOnlyList<MafStepInput> inputs)
    {
        List<MafContextValue> values = [];
        foreach (MafStepInput input in inputs
            .Where(input => input.Role == ExecutionPortRole.Content)
            .OrderBy(input => input.Order))
        {
            if (input.Context.Count > 0)
            {
                values.AddRange(input.Context);
                continue;
            }

            if (input.Text.Length > 0)
            {
                values.Add(new MafContextValue(input.Port, input.Text, SourceText(input)));
            }
        }

        return values;
    }

    private static string ContextText(IReadOnlyList<MafContextValue> context) =>
        string.Join("\n\n", context.Select(value => value.Text).Where(text => text.Length > 0));

    private static ExecutionOutputValue? Output(
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> outputs,
        PortName name)
    {
        foreach ((ExecutionPortName port, ExecutionOutputValue value) in outputs)
        {
            if (string.Equals(port.Value, name.Value, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }
}