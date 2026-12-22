using Kuroe.Maf.Definition;
using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>MAF 容器发布节点：发布来源齐备、门控与触发满足且发布来源有新版本时发布输出，不建立 Kuroe 执行。</summary>
internal sealed class MafContainerNode(MafContainer container) : Executor<MafStepMessage>(container.Id.Value)
{
    private MafStepMessage? _current;

    private MafInstanceId _instance = MafInstanceId.Root;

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

        MafNodeId source = message.Step;
        PublicationRevision revision = message.Revision > PublicationRevision.None
            ? message.Revision
            : PublicationRevision.Initial;
        await context.WriteAsync(Key(MafStateName.SourceSeen(source)), true, cancellationToken).ConfigureAwait(false);
        await context.WriteAsync(Key(MafStateName.SourceRevision(source)), revision, cancellationToken).ConfigureAwait(false);
        foreach (MafStepOutput output in message.Outputs)
        {
            MafContainerPortKey binding = new(source, output.Port);
            await context
                .WriteAsync(Key(MafStateName.ContainerText(binding)), output.Text, cancellationToken)
                .ConfigureAwait(false);
            await context
                .WriteAsync(Key(MafStateName.ContainerFires(binding)), output.Fires, cancellationToken)
                .ConfigureAwait(false);
            await context
                .WriteAsync<MafContextValue[]>(Key(MafStateName.ContainerContext(binding)), [.. output.Context], cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>登记实例并维护当前实例；旧实例消息不切回当前实例。</summary>
    private async ValueTask EnsureInstanceAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        MafInstanceId[] instances = await context
            .ReadAsync<MafInstanceId[]>(MetaKey(MafStateName.Instances), cancellationToken)
            .ConfigureAwait(false) ?? [];
        bool known = instances.Contains(_instance);
        if (!known)
        {
            await context
                .WriteAsync<MafInstanceId[]>(MetaKey(MafStateName.Instances), [.. instances, _instance], cancellationToken)
                .ConfigureAwait(false);
        }

        MafInstanceId? current = await context
            .ReadAsync<MafInstanceId>(MetaKey(MafStateName.CurrentInstance), cancellationToken)
            .ConfigureAwait(false);
        if (!known || current is null)
        {
            await context
                .WriteAsync(MetaKey(MafStateName.CurrentInstance), _instance, cancellationToken)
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
            .ReadAsync<int>(Key(MafStateName.Publications), cancellationToken)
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
        await context.WriteAsync(Key(MafStateName.Publications), next, cancellationToken).ConfigureAwait(false);
        MafStateKey revisionKey = PublicationKey(MafStateName.ContainerOutputRevision(container.Id));
        PublicationRevision outputRevision = await context
            .ReadAsync<PublicationRevision>(revisionKey, cancellationToken)
            .ConfigureAwait(false);
        outputRevision = outputRevision.Next();
        await context.WriteAsync(revisionKey, outputRevision, cancellationToken).ConfigureAwait(false);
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
                .ReadAsync<bool>(Key(MafStateName.SourceSeen(source)), cancellationToken)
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
            return await FreshAsync(trigger.SourceNode, context, cancellationToken).ConfigureAwait(false);
        }

        foreach (MafNodeId source in sources.Distinct())
        {
            if (await FreshAsync(source, context, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }

    private async ValueTask<bool> FreshAsync(
        MafNodeId source,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        PublicationRevision revision = await context
            .ReadAsync<PublicationRevision>(Key(MafStateName.SourceRevision(source)), cancellationToken)
            .ConfigureAwait(false);
        PublicationRevision consumed = await context
            .ReadAsync<PublicationRevision>(Key(MafStateName.SourceConsumed(source)), cancellationToken)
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

        MafContainerPortKey binding = new(trigger.SourceNode, trigger.SourcePort);
        bool? fires = await context
            .ReadAsync<bool?>(Key(MafStateName.ContainerFires(binding)), cancellationToken)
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
                    .ReadAsync<bool>(Key(MafStateName.SourceSeen(source)), cancellationToken)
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

        MafContainerPortKey binding = new(source, port);
        bool? fires = await context
            .ReadAsync<bool?>(Key(MafStateName.ContainerFires(binding)), cancellationToken)
            .ConfigureAwait(false);

        return fires ?? true;
    }

    private async ValueTask<MafStepOutput> OutputAsync(
        MafContainerOutput output,
        PublicationRevision revision,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        string text = string.Empty;
        bool fires = true;
        IReadOnlyList<MafContextValue> values = [];
        if (output.SourceNode is { } source && output.SourcePort is { } port)
        {
            MafContainerPortKey binding = new(source, port);
            text = await context
                .ReadAsync<string>(Key(MafStateName.ContainerText(binding)), cancellationToken)
                .ConfigureAwait(false) ?? string.Empty;
            bool? outputFires = await context
                .ReadAsync<bool?>(Key(MafStateName.ContainerFires(binding)), cancellationToken)
                .ConfigureAwait(false);
            fires = outputFires ?? true;
            values = await context
                .ReadAsync<MafContextValue[]>(Key(MafStateName.ContainerContext(binding)), cancellationToken)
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
        foreach (MafNodeId source in sources.Distinct())
        {
            PublicationRevision revision = await context
                .ReadAsync<PublicationRevision>(Key(MafStateName.SourceRevision(source)), cancellationToken)
                .ConfigureAwait(false);
            await context
                .WriteAsync(Key(MafStateName.SourceConsumed(source)), revision, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private MafStateKey Key(MafStateName name) =>
        MafStateKey.Instance(container.Id, _instance, name);

    private MafStateKey MetaKey(MafStateName name) =>
        MafStateKey.Meta(container.Id, name);

    /// <summary>发布版本所在作用域：父实例，根容器回落到元状态。</summary>
    private MafStateKey PublicationKey(MafStateName name) =>
        container.InstanceBoundary is { } boundary
            ? MafStateKey.Instance(boundary.ParentContainer, _instance.Parent ?? MafInstanceId.Root, name)
            : MetaKey(name);

    private readonly record struct GateState(bool Ready, bool Admitted);
}

/// <summary>一次容器发布事件的数据：容器标识、发布版本与实例。</summary>
internal sealed record MafContainerPublication(
    MafNodeId Container,
    PublicationRevision Revision,
    MafInstanceId Instance);
