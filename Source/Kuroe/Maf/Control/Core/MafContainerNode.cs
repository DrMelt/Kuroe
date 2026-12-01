using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>MAF 容器发布节点：直接成员齐备、门控满足且成员有新版本时发布输出，不建立 Kuroe 执行。</summary>
internal sealed class MafContainerNode(MafContainer container) : Executor<MafStepMessage>(container.Id.Value)
{
    private const string SeenPrefix = "seen:";
    private const string RevisionPrefix = "rev:";
    private const string TextPrefix = "text:";
    private const string FiresPrefix = "fires:";
    private const string ContextPrefix = "context:";
    private const string ConsumedPrefix = "use:";

    private MafStepMessage? _current;

    private MafInstanceId _instance = MafInstanceId.Root;

    private string InputScope => MafStateKey.InstanceScope(container.Id, _instance);

    private string MetaScope => MafStateKey.MetaScope(container.Id);

    [SendsMessage(typeof(MafStepMessage))]
    public override async ValueTask HandleAsync(
        MafStepMessage message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        _current = message;
        if (message.Step == container.Id)
        {
            return;
        }

        _instance = MafInstanceResolver.ResolveContainer(container.InstanceBoundary, message);
        await EnsureInstanceAsync(context, cancellationToken).ConfigureAwait(false);

        string source = message.Step.Value;
        long revision = message.Revision > 0 ? message.Revision : 1;
        await context.QueueStateUpdateAsync(SeenKey(source), true, InputScope, cancellationToken).ConfigureAwait(false);
        await context.QueueStateUpdateAsync(RevisionKey(source), revision, InputScope, cancellationToken).ConfigureAwait(false);
        foreach (MafStepOutput output in message.Outputs)
        {
            string binding = Key(source, output.Port);
            await context
                .QueueStateUpdateAsync(TextKey(binding), output.Text, InputScope, cancellationToken)
                .ConfigureAwait(false);
            await context
                .QueueStateUpdateAsync(FiresKey(binding), output.Fires, InputScope, cancellationToken)
                .ConfigureAwait(false);
            await context
                .QueueStateUpdateAsync<MafContextValue[]>(ContextKey(binding), [.. output.Context], InputScope, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>登记实例并维护当前实例；旧实例消息不切回当前实例。</summary>
    private async ValueTask EnsureInstanceAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        MafInstanceId[] instances = await context
            .ReadStateAsync<MafInstanceId[]>(MafStateKey.Instances, MetaScope, cancellationToken)
            .ConfigureAwait(false) ?? [];
        bool known = instances.Contains(_instance);
        if (!known)
        {
            await context
                .QueueStateUpdateAsync<MafInstanceId[]>(MafStateKey.Instances, [.. instances, _instance], MetaScope, cancellationToken)
                .ConfigureAwait(false);
        }

        MafInstanceId? current = await context
            .ReadStateAsync<MafInstanceId>(MafStateKey.CurrentInstance, MetaScope, cancellationToken)
            .ConfigureAwait(false);
        if (!known || current is null)
        {
            await context
                .QueueStateUpdateAsync(MafStateKey.CurrentInstance, _instance, MetaScope, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    protected override async ValueTask OnMessageDeliveryFinishedAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await PublishAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await context
                .AddEventAsync(
                    new WorkflowOutputEvent(new MafContainerFailed(container, ex.Message, _instance), container.Id.Value),
                    cancellationToken)
                .ConfigureAwait(false);
            await context.RequestHaltAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask PublishAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        MafStepMessage? message = _current;
        if (message is null || message.Step == container.Id)
        {
            return;
        }

        int count = await context
            .ReadStateAsync<int>(MafStateKey.Publications, InputScope, cancellationToken)
            .ConfigureAwait(false);
        if (count >= container.MaxExecutions)
        {
            return;
        }

        if (!await SourcesReadyAsync(context, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        GateState gates = await ReadGatesAsync(context, cancellationToken).ConfigureAwait(false);
        if (!gates.Ready)
        {
            return;
        }

        IReadOnlyList<MafNodeId> members = container.Members;
        if (!await MembersDrivenAsync(members, context, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (!gates.Admitted)
        {
            await ConsumeAsync(members, context, cancellationToken).ConfigureAwait(false);
            return;
        }

        int next = count + 1;
        await context.QueueStateUpdateAsync(MafStateKey.Publications, next, InputScope, cancellationToken).ConfigureAwait(false);
        int outputRevision = await context
            .ReadStateAsync<int>(MafStateKey.OutputRevision, InputScope, cancellationToken)
            .ConfigureAwait(false) + 1;
        await context.QueueStateUpdateAsync(MafStateKey.OutputRevision, outputRevision, InputScope, cancellationToken).ConfigureAwait(false);
        List<MafStepOutput> outputs = [];
        foreach (MafContainerOutput output in container.DynamicOutputs)
        {
            outputs.Add(await OutputAsync(output, outputRevision, context, cancellationToken).ConfigureAwait(false));
        }

        await ConsumeAsync(members, context, cancellationToken).ConfigureAwait(false);
        MafStepMessage published = new(container.Id, outputs)
        {
            Revision = outputRevision,
            Instance = _instance,
        };
        await context.AddEventAsync(new WorkflowOutputEvent(new MafContainerPublication(container.Id, outputRevision, _instance), container.Id.Value), cancellationToken).ConfigureAwait(false);
        await context.SendMessageAsync(published, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<bool> SourcesReadyAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        IEnumerable<MafNodeId> sources = container.Members
            .Concat(container.DynamicOutputs.Select(output => output.SourceNode).OfType<MafNodeId>());
        foreach (MafNodeId source in sources.Distinct())
        {
            bool seen = await context
                .ReadStateAsync<bool>(SeenKey(source.Value), InputScope, cancellationToken)
                .ConfigureAwait(false);
            if (!seen)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>门控齐备与放行：门控自身的新版本不驱动发布。</summary>
    private async ValueTask<GateState> ReadGatesAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        bool allSeen = true;
        bool admitted = true;
        foreach (MafContainerGate gate in container.Gates)
        {
            bool seen = gate.StartPort is not null;
            if (!seen && gate.UpstreamNode is { } source)
            {
                seen = await context
                    .ReadStateAsync<bool>(SeenKey(source.Value), InputScope, cancellationToken)
                    .ConfigureAwait(false);
            }

            if (!seen)
            {
                allSeen = false;
                continue;
            }

            bool fires = gate.StartPort is not null
                || await FiresAsync(gate, context, cancellationToken).ConfigureAwait(false);
            if (gate.CarriesTrigger
                && (gate.Condition == MafTriggerCondition.Negative ? fires : !fires))
            {
                admitted = false;
            }
        }

        return new GateState(allSeen, admitted);
    }

    private async ValueTask<bool> FiresAsync(
        MafContainerGate gate,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (gate.UpstreamNode is not { } source || gate.UpstreamPort is not { } port)
        {
            return true;
        }

        bool? fires = await context
            .ReadStateAsync<bool?>(FiresKey(Key(source.Value, port)), InputScope, cancellationToken)
            .ConfigureAwait(false);

        return fires ?? true;
    }

    private async ValueTask<bool> MembersDrivenAsync(
        IReadOnlyList<MafNodeId> members,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        foreach (string member in members.Select(value => value.Value))
        {
            long revision = await context
                .ReadStateAsync<long>(RevisionKey(member), InputScope, cancellationToken)
                .ConfigureAwait(false);
            long consumed = await context
                .ReadStateAsync<long>(ConsumedKey(member), InputScope, cancellationToken)
                .ConfigureAwait(false);
            if (revision > consumed)
            {
                return true;
            }
        }

        return false;
    }

    private async ValueTask<MafStepOutput> OutputAsync(
        MafContainerOutput output,
        long revision,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        string text = string.Empty;
        bool fires = true;
        IReadOnlyList<MafContextValue> values = [];
        if (output.SourceNode is { } source && output.SourcePort is { } port)
        {
            string binding = Key(source.Value, port);
            text = await context
                .ReadStateAsync<string>(TextKey(binding), InputScope, cancellationToken)
                .ConfigureAwait(false) ?? string.Empty;
            bool? outputFires = await context
                .ReadStateAsync<bool?>(FiresKey(binding), InputScope, cancellationToken)
                .ConfigureAwait(false);
            fires = outputFires ?? true;
            values = await context
                .ReadStateAsync<MafContextValue[]>(ContextKey(binding), InputScope, cancellationToken)
                .ConfigureAwait(false) ?? [];
        }

        return new MafStepOutput(container.Id, output.Port, text)
        {
            Fires = fires,
            Context = values,
            Revision = revision,
        };
    }

    /// <summary>消费成员当前版本；门控不满足时也消费，避免后续门控变化触发过期发布。</summary>
    private async ValueTask ConsumeAsync(
        IReadOnlyList<MafNodeId> members,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        foreach (string member in members.Select(value => value.Value))
        {
            long revision = await context
                .ReadStateAsync<long>(RevisionKey(member), InputScope, cancellationToken)
                .ConfigureAwait(false);
            await context
                .QueueStateUpdateAsync(ConsumedKey(member), revision, InputScope, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static string SeenKey(string source) => $"{SeenPrefix}{source}";

    private static string RevisionKey(string source) => $"{RevisionPrefix}{source}";

    private static string Key(string source, PortName port) =>
        MafStateKey.Binding(source, port.Value);

    private static string TextKey(string binding) => $"{TextPrefix}{binding}";

    private static string FiresKey(string binding) => $"{FiresPrefix}{binding}";

    private static string ContextKey(string binding) => $"{ContextPrefix}{binding}";

    private static string ConsumedKey(string source) => $"{ConsumedPrefix}{source}";


    private readonly record struct GateState(bool Ready, bool Admitted);
}

/// <summary>一次容器发布事件的数据：容器标识、实例内发布次数与实例。</summary>
internal sealed record MafContainerPublication(
    MafNodeId Container,
    int Count,
    MafInstanceId Instance);
