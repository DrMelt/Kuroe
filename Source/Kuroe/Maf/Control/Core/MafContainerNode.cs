using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>MAF 容器发布节点：发布来源齐备、门控与触发满足且发布来源有新版本时发布输出，不建立 Kuroe 执行。</summary>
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

    /// <summary>发布版本所在作用域：父实例，根容器回落到元状态。</summary>
    private string PublicationScope =>
        container.InstanceBoundary is { } boundary
            ? MafStateKey.InstanceScope(boundary.ParentContainer, _instance.Parent ?? MafInstanceId.Root)
            : MetaScope;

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

        IReadOnlyList<MafNodeId> sources = PublicationSources();
        if (!await SourcesReadyAsync(sources, context, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        GateState gates = await ReadGatesAsync(context, cancellationToken).ConfigureAwait(false);
        if (!gates.Ready)
        {
            return;
        }

        if (!await DrivenAsync(sources, context, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (!gates.Admitted || !await TriggerAdmitsAsync(context, cancellationToken).ConfigureAwait(false))
        {
            await ConsumeAsync(sources, context, cancellationToken).ConfigureAwait(false);
            return;
        }

        int next = count + 1;
        await context.QueueStateUpdateAsync(MafStateKey.Publications, next, InputScope, cancellationToken).ConfigureAwait(false);
        string revisionKey = MafStateKey.ContainerOutputRevision(container.Id);
        int outputRevision = await context
            .ReadStateAsync<int>(revisionKey, PublicationScope, cancellationToken)
            .ConfigureAwait(false) + 1;
        await context.QueueStateUpdateAsync(revisionKey, outputRevision, PublicationScope, cancellationToken).ConfigureAwait(false);
        List<MafStepOutput> outputs = [];
        foreach (MafContainerOutput output in container.DynamicOutputs)
        {
            outputs.Add(await OutputAsync(output, outputRevision, context, cancellationToken).ConfigureAwait(false));
        }

        await ConsumeAsync(sources, context, cancellationToken).ConfigureAwait(false);
        MafStepMessage published = new(container.Id, outputs)
        {
            Revision = outputRevision,
            Instance = _instance,
        };
        await context.AddEventAsync(new WorkflowOutputEvent(new MafContainerPublication(container.Id, outputRevision, _instance), container.Id.Value), cancellationToken).ConfigureAwait(false);
        await context.SendMessageAsync(published, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>本次发布依赖的来源：有触发时取触发与输出来源，有输出来源时取输出来源，否则取全部直接成员。</summary>
    private IReadOnlyList<MafNodeId> PublicationSources()
    {
        MafNodeId[] outputSources =
        [
            .. container.Outputs
                .Select(output => output.SourceNode)
                .OfType<MafNodeId>(),
        ];

        if (container.PublishTrigger is { } trigger)
        {
            return [trigger.SourceNode, .. outputSources.Where(source => source != trigger.SourceNode)];
        }

        return outputSources.Length > 0 ? [.. outputSources.Distinct()] : container.Members;
    }

    private async ValueTask<bool> SourcesReadyAsync(
        IReadOnlyList<MafNodeId> sources,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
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

    /// <summary>发布是否由新版本驱动：有触发时只认触发来源，否则认任一发布来源。</summary>
    private async ValueTask<bool> DrivenAsync(
        IReadOnlyList<MafNodeId> sources,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (container.PublishTrigger is { } trigger)
        {
            return await FreshAsync(trigger.SourceNode.Value, context, cancellationToken).ConfigureAwait(false);
        }

        foreach (MafNodeId source in sources.Distinct())
        {
            if (await FreshAsync(source.Value, context, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }

    private async ValueTask<bool> FreshAsync(
        string source,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        long revision = await context
            .ReadStateAsync<long>(RevisionKey(source), InputScope, cancellationToken)
            .ConfigureAwait(false);
        long consumed = await context
            .ReadStateAsync<long>(ConsumedKey(source), InputScope, cancellationToken)
            .ConfigureAwait(false);

        return revision > consumed;
    }

    /// <summary>发布触发为 true 时放行；未配置触发时恒放行。</summary>
    private async ValueTask<bool> TriggerAdmitsAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (container.PublishTrigger is not { } trigger)
        {
            return true;
        }

        bool? fires = await context
            .ReadStateAsync<bool?>(FiresKey(Key(trigger.SourceNode.Value, trigger.SourcePort)), InputScope, cancellationToken)
            .ConfigureAwait(false);

        return fires ?? true;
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

    /// <summary>消费发布来源的当前版本；门控或触发不满足时也消费，避免后续变化触发过期发布。</summary>
    private async ValueTask ConsumeAsync(
        IReadOnlyList<MafNodeId> sources,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        foreach (string source in sources.Select(value => value.Value).Distinct())
        {
            long revision = await context
                .ReadStateAsync<long>(RevisionKey(source), InputScope, cancellationToken)
                .ConfigureAwait(false);
            await context
                .QueueStateUpdateAsync(ConsumedKey(source), revision, InputScope, cancellationToken)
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
