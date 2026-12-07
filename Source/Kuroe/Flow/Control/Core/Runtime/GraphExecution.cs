using ErrorOr;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Records.Shared;
using Kuroe.Flow.Records.Shared;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Ports;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Restore;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Flow.Control.Runtime;

/// <summary>图执行：一次图节点的执行。装配图侧输入并转换中性产出与契约。</summary>
public sealed class GraphExecution : IGraphExecution
{
    private readonly IExecution _unit;

    /// <summary>底层中性执行。</summary>
    internal IExecution Unit => _unit;

    /// <inheritdoc/>
    internal event Action? Changed
    {
        add => _unit.Changed += value;
        remove => _unit.Changed -= value;
    }

    internal GraphExecution(
        GraphExecutionInput input,
        IExecution unit,
        int controlVersion,
        IGraphNodeCapabilities capabilities)
    {
        Input = input;
        ControlVersion = controlVersion;
        Request = unit.Request;
        Invocation = BuildInvocation(input, Request, capabilities);
        _unit = unit;
    }

    /// <summary>从存档恢复一次已收口的执行。未收口的执行记为已中断。</summary>
    internal static GraphExecution Restore(
        ExecutionRecord record,
        GraphExecutionInput input,
        ITaskExecutionGateway executions,
        IGraphNodeCapabilities capabilities)
    {
        ExecutionRequest request = BuildRequest(input, capabilities);
        if (record.Executor != request.Executor)
        {
            throw new FormatException(
                $"存档执行的执行器 {record.Executor} 与步骤 {request.Step} 的执行器 {request.Executor} 不一致。");
        }

        if (record.Report.Executor != record.Executor)
        {
            throw new FormatException(
                $"存档报告的执行器 {record.Report.Executor} 与执行记录的 {record.Executor} 不一致。");
        }

        IExecution unit = executions.Restore(
            new ExecutionRestorePlan(
                record.Id,
                request,
                record.CreatedAt,
                record.State,
                record.Progress,
                record.StartedAt,
                record.FinishedAt,
                record.Failures,
                FromRecord(record.Usage),
                record.RestoreData is { } data ? new ExecutionRestoreState(data.Format, data.Payload) : null,
                NeutralContract(record.Contract),
                record.Report,
                record.ContinuedFrom,
                record.Output is { } output
                    ? ExecutionOutput.FromPorts(output.Values ?? [])
                    : null));

        return new GraphExecution(input, unit, 0, capabilities);
    }

    /// <inheritdoc/>
    public ExecutionId Id => _unit.Id;

    /// <summary>本次执行的输入。</summary>
    public GraphExecutionInput Input { get; }

    /// <inheritdoc/>
    public ExecutionRequest Request { get; }

    /// <summary>本次执行的装配结果。</summary>
    internal ExecutionInvocation Invocation { get; }

    /// <inheritdoc/>
    public DateTimeOffset CreatedAt => _unit.CreatedAt;

    /// <summary>创建时的任务控制代次，用于收口时判断控制动作是否已经发生。</summary>
    internal int ControlVersion { get; }

    /// <inheritdoc/>
    public ExecutionState State => _unit.State;

    /// <inheritdoc/>
    public bool IsLive => _unit.IsLive;

    /// <summary>模型输出的一段流式内容，按到达顺序给出。</summary>
    public event ProcessContentHandler? ContentEmitted
    {
        add => _unit.ContentEmitted += value;
        remove => _unit.ContentEmitted -= value;
    }

    /// <summary>一条需要即时呈现的过程记录。</summary>
    public event JournalEntryHandler? EntryEmitted
    {
        add => _unit.EntryEmitted += value;
        remove => _unit.EntryEmitted -= value;
    }

    /// <summary>执行进入运行态后触发一次，任务侧据此记录一次执行尝试。</summary>
    internal event Action? Started
    {
        add => _unit.Started += value;
        remove => _unit.Started -= value;
    }

    /// <summary>本次执行保留的恢复数据，作为执行历史，成功与完成后仍在。</summary>
    internal ExecutionRestoreState? RestoreData => _unit.RestoreData;

    /// <summary>恢复数据变化后触发，存档捕获据此写盘。</summary>
    internal event Action? RestoreDataChanged
    {
        add => _unit.RestoreDataChanged += value;
        remove => _unit.RestoreDataChanged -= value;
    }

    /// <summary>本次执行从哪次执行恢复，独立执行时为空。</summary>
    internal ExecutionId? ContinuedFrom => _unit.ContinuedFrom;

    /// <inheritdoc/>
    internal GraphExecutionContract Contract => ToContract(_unit.Contract);

    /// <inheritdoc/>
    internal ExecutionOutput? Output => _unit.Output;

    /// <inheritdoc/>
    public GraphExecutionSnapshot Snapshot()
    {
        ExecutionSnapshot unit = _unit.Snapshot();

        return new GraphExecutionSnapshot(
            _unit.Id,
            Input,
            unit.State,
            unit.Progress,
            unit.CreatedAt,
            unit.StartedAt,
            unit.FinishedAt,
            unit.Failures,
            unit.Journal,
            unit.Usage,
            unit.RestoreData is not null,
            unit.ContinuedFrom)
        {
            Output = unit.Output,
        };
    }

    internal static ExecutionRequest BuildRequest(
        GraphExecutionInput input,
        IGraphNodeCapabilities capabilities) =>
        new(
            new ExecutionOwnerId(input.Task.Value),
            GraphRecordSteps.Format(input.Node),
            ExecutorOf(input, capabilities),
            [
                .. input.InputPorts.Select(port => new ExecutionInputPort(
                    new ExecutionPortName(port.Name.Value),
                    KindOf(port.Type),
                    !port.Optional,
                    port.Default,
                    port.Description)),
            ],
            [
                .. input.Inputs.Select(value => new ExecutionInputValue(
                    new ExecutionPortName(value.Port.Value),
                    value.Text,
                    SourceOf(value.Value.Origin),
                    GraphRecordSources.Write(value.Value.Origin))
                {
                    Parts =
                    [
                        new ExecutionValuePart(
                            value.Value.Text,
                            SourceOf(value.Value.Origin),
                            GraphRecordSources.Write(value.Value.Origin)),
                    ],
                }),
            ],
            [
                .. input.OutputPorts.Select(port =>
                {
                    NodeOutputOrigin origin = input.Type.OutputOrigin(port);
                    bool required = origin == NodeOutputOrigin.Contract
                        && input.RequiredPorts.Any(required => required.Name == port.Name);

                    return new ExecutionOutputPort(
                        new ExecutionPortName(port.Name.Value),
                        KindOf(port.Type),
                        required,
                        port.Trigger,
                        port.Description)
                    {
                        Origin = origin == NodeOutputOrigin.Contract
                            ? ExecutionOutputOrigin.Contract
                            : ExecutionOutputOrigin.Executor,
                    };
                }),
            ]);

    internal static ExecutionInvocation BuildInvocation(
        GraphExecutionInput input,
        ExecutionRequest request,
        IGraphNodeCapabilities capabilities)
    {
        ExecutionParameterContext context = new(
            request.Owner,
            request.Step,
            input.ExecutionCount,
            input.MaxAttempts,
            request.InputPorts,
            request.Inputs,
            request.OutputPorts,
            input.Declaration?.Model);

        IExecutionBinder binder = capabilities.Execution(input.Type)
            ?? throw new InvalidOperationException($"节点类型 {input.Type.Kind.Value} 没有执行器绑定。");
        ErrorOr<IExecutionParameters> parameters = binder.Parameters(context);
        if (parameters.IsError)
        {
            throw new InvalidOperationException(parameters.FirstError.Description);
        }

        return new ExecutionInvocation(
            GraphRecordSteps.Format(input.Node),
            binder.Executor,
            binder.RunnerFactory,
            parameters.Value);
    }

    /// <summary>节点类型的执行器身份，由执行器绑定给出。绑定身份必须与类型声明的身份一致，展示与执行使用同一身份。</summary>
    private static ExecutorIdentity ExecutorOf(
        GraphExecutionInput input,
        IGraphNodeCapabilities capabilities) => NodeExecutors.Of(input.Type, BinderOf(input, capabilities));

    /// <summary>节点类型的执行器绑定，类型没有绑定时报出。</summary>
    private static IExecutionBinder BinderOf(
        GraphExecutionInput input,
        IGraphNodeCapabilities capabilities) =>
        capabilities.Execution(input.Type)
            ?? throw new InvalidOperationException($"节点类型 {input.Type.Kind.Value} 没有执行器绑定。");

    private static string? SourceOf(ContextSource source) => source switch
    {
        ExecutionSource execution => $"节点「{execution.Node}」的端口「{execution.Port}」产出",
        ContainerPortSource container => $"节点「{container.Container}」的端口「{container.Port}」产出",
        InputSource input => $"节点「{input.Node}」的输入",
        StartSource start => $"流程起点端口「{start.Port}」",
        ConstantSource constant => $"节点「{constant.Node}」常量端口「{constant.Port}」",
        DefaultSource value => $"节点「{value.Node}」的端口「{value.Port}」默认值",
        _ => null,
    };

    private static ExecutionPortKind KindOf(PortType type)
    {
        if (type == PortTypes.Context)
        {
            return ExecutionPortKind.Context;
        }

        return type == PortTypes.Signal ? ExecutionPortKind.Signal : ExecutionPortKind.Text;
    }

    private static ExecutionUsage FromRecord(ExecutionUsageRecord usage) =>
        new(
            usage.RequestCount,
            usage.RequestsWithoutUsage,
            new TokenUsage(
                usage.Tokens.Input,
                usage.Tokens.Output,
                usage.Tokens.Total,
                usage.Tokens.CachedInput,
                usage.Tokens.Reasoning))
        {
            ContextTokens = usage.ContextTokens,
        };

    private static ExecutionContract NeutralContract(ExecutionContractRecord? contract) =>
        contract is null
            ? ExecutionContract.Empty
            : new ExecutionContract(
                contract.Outputs?.ToDictionary(
                    pair => new ExecutionPortName(pair.Key.Value),
                    pair => new ExecutionOutputValue(
                        new ExecutionPortName(pair.Key.Value),
                        pair.Value.Text,
                        pair.Value.Fires)),
                contract.CannotComplete);

    private static GraphExecutionContract ToContract(ExecutionContract contract) =>
        new(
            contract.Outputs?.ToDictionary(
                pair => new PortName(pair.Key.Value),
                pair => new PortValue(pair.Value.Text, pair.Value.Fires)),
            contract.CannotComplete);

    /// <summary>把图侧契约状态转为中性形状，供恢复计划装配使用。</summary>
    internal static ExecutionContract ToNeutralContract(GraphExecutionContract contract) =>
        new(
            contract.Ports?.ToDictionary(
                pair => new ExecutionPortName(pair.Key.Value),
                pair => new ExecutionOutputValue(
                    new ExecutionPortName(pair.Key.Value),
                    pair.Value.Text,
                    pair.Value.Fires)),
            contract.CannotComplete);
}