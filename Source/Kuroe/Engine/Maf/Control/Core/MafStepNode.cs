using Kuroe.Maf.Definition;
using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>执行一个步骤：接收输入绑定、按启动组判定齐备、调用执行桥接并发送产出。</summary>
internal delegate ValueTask<MafStepRunResult> MafStepRun(
    MafStep step,
    IReadOnlyList<MafStepInput> inputs,
    int attempt,
    CancellationToken cancellationToken);

/// <summary>MAF 步骤节点：按输入计划累积来源、按启动组判定齐备，执行次数与发布状态保存到工作流状态。</summary>
internal sealed class MafStepNode(
    MafStep step,
    Func<IReadOnlyList<MafStepOutput>, IReadOnlyList<MafStepInput>> plans,
    MafStepRun run) : Executor<MafStepMessage>(step.Id.Value)
{
    private IReadOnlyList<MafStepInput> _current = [];

    private MafInstanceId _instance = MafInstanceId.Root;

    [SendsMessage(typeof(MafStepMessage))]
    public override async ValueTask HandleAsync(
        MafStepMessage message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MafStepInput> current = plans(message.Outputs);
        _current = current;
        _instance = MafInstanceResolver.ResolveStep(step.InstanceBoundary, message);
        if (step.ExternalStart && message.Step == MafStartExecutor.StartStepId)
        {
            await context.WriteAsync(Key(MafStateName.Activated), true, cancellationToken).ConfigureAwait(false);
        }

        for (int index = 0; index < current.Count; index++)
        {
            MafStepInput input = current[index];
            if (input.UpstreamNode is not { } upstream || input.UpstreamPort is not { } port)
            {
                continue;
            }

            MafStepOutput? output = message.Outputs.FirstOrDefault(candidate =>
                candidate.Step == upstream && candidate.Port == port);
            if (output is null)
            {
                continue;
            }

            MafBindingKey binding = Binding(input);
            MafContextValue[] values = [.. output.Context];
            await context.WriteAsync(Key(MafStateName.Text(binding)), output.Text, cancellationToken).ConfigureAwait(false);
            await context.WriteAsync(Key(MafStateName.Fires(binding)), output.Fires, cancellationToken).ConfigureAwait(false);
            await context.WriteAsync(Key(MafStateName.Context(binding)), values, cancellationToken).ConfigureAwait(false);
            await context.WriteAsync(
                Key(MafStateName.Revision(binding)),
                output.Revision > PublicationRevision.None ? output.Revision : PublicationRevision.Initial,
                cancellationToken).ConfigureAwait(false);
            await context.WriteAsync(Key(MafStateName.Seen(binding)), true, cancellationToken).ConfigureAwait(false);
        }
    }

    protected override async ValueTask OnMessageDeliveryFinishedAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MafStepInput> current = _current;
        bool activated = !step.ExternalStart
            || await context.ReadAsync<bool>(Key(MafStateName.Activated), cancellationToken).ConfigureAwait(false);
        if (!activated)
        {
            return;
        }

        if (await StoppedAsync(context, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (current.Count == 0)
        {
            await ActivateAsync(context, cancellationToken).ConfigureAwait(false);
            await ExecuteAsync([], context, cancellationToken).ConfigureAwait(false);
            return;
        }

        bool[] available = new bool[current.Count];
        bool[] accepted = new bool[current.Count];
        for (int index = 0; index < current.Count; index++)
        {
            MafStepInput input = current[index];
            if (input.UpstreamNode is null)
            {
                available[index] = true;
                accepted[index] = !input.CarriesTrigger || input.Condition == MafTriggerCondition.Positive;
                continue;
            }

            bool seen = await context
                .ReadAsync<bool>(Key(MafStateName.Seen(Binding(input))), cancellationToken)
                .ConfigureAwait(false);
            if (!seen)
            {
                continue;
            }

            bool fires = await context
                .ReadAsync<bool>(Key(MafStateName.Fires(Binding(input))), cancellationToken)
                .ConfigureAwait(false);
            available[index] = true;
            accepted[index] = !input.CarriesTrigger
                || (input.Condition == MafTriggerCondition.Negative ? !fires : fires);
        }

        bool staticReady = true;
        for (int index = 0; index < current.Count; index++)
        {
            MafStepInput input = current[index];
            if (input.Group < 0 && input.UpstreamNode is not null && (!available[index] || !accepted[index]))
            {
                staticReady = false;
                break;
            }
        }

        if (!staticReady)
        {
            return;
        }

        if (step.ExternalStart)
        {
            await ActivateAsync(context, cancellationToken).ConfigureAwait(false);
            List<int> all = [.. Enumerable.Range(0, current.Count).Where(index => available[index] && accepted[index])];
            await ExecuteAsync(all, context, cancellationToken).ConfigureAwait(false);
            return;
        }

        int? group = await DrivenGroupAsync(current, available, accepted, context, cancellationToken).ConfigureAwait(false);
        if (group is null)
        {
            if (!current.Any(input => input.Group >= 0))
            {
                await ExecuteAsync(
                    [.. Enumerable.Range(0, current.Count).Where(index => current[index].Group < 0)],
                    context,
                    cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        List<int> selected =
        [
            .. Enumerable.Range(0, current.Count).Where(index => current[index].Group < 0),
            .. Enumerable.Range(0, current.Count).Where(index => current[index].Group == group),
        ];
        await ExecuteAsync(selected, context, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>按启动组选择首个有新版本驱动的齐备组。组内信号输入存在时只认信号来源的新版本。
    /// 开始端口来源在步骤首次执行前为任务启动版本 1，首次执行消费全部开始来源版本。</summary>
    private async ValueTask<int?> DrivenGroupAsync(
        IReadOnlyList<MafStepInput> current,
        bool[] available,
        bool[] accepted,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        int count = await context
            .ReadAsync<int>(Key(MafStateName.Count), cancellationToken)
            .ConfigureAwait(false);
        IEnumerable<int> groups = current
            .Where(input => input.Group >= 0)
            .Select(input => input.Group)
            .Distinct()
            .Order();
        foreach (int group in groups)
        {
            int[] indices = [.. Enumerable.Range(0, current.Count).Where(index => current[index].Group == group)];
            if (!indices.All(index => available[index] && accepted[index]))
            {
                continue;
            }

            MafStepInput[] inputs = [.. indices.Select(index => current[index])];
            MafStepInput[] driving = inputs.Any(input => input.Signal)
                ? [.. inputs.Where(input => input.Signal)]
                : inputs;
            foreach (MafStepInput input in driving)
            {
                PublicationRevision revision = await RevisionAsync(input, count, context, cancellationToken).ConfigureAwait(false);
                PublicationRevision consumed = await ConsumedAsync(input, context, cancellationToken).ConfigureAwait(false);
                if (revision > consumed)
                {
                    return group;
                }
            }
        }

        return null;
    }

    /// <summary>输入来源的当前版本：上游取发布版本，开始来源在步骤首次执行前取任务启动版本。</summary>
    private async ValueTask<PublicationRevision> RevisionAsync(
        MafStepInput input,
        int executions,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (input.UpstreamNode is null)
        {
            return executions == 0 ? PublicationRevision.Initial : PublicationRevision.None;
        }

        PublicationRevision revision = await context
            .ReadAsync<PublicationRevision>(Key(MafStateName.Revision(Binding(input))), cancellationToken)
            .ConfigureAwait(false);

        return revision > PublicationRevision.None ? revision : PublicationRevision.Initial;
    }

    /// <summary>输入来源的已消费版本：开始来源由首次执行统一消费，不单独记录。</summary>
    private async ValueTask<PublicationRevision> ConsumedAsync(
        MafStepInput input,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (input.UpstreamNode is null)
        {
            return PublicationRevision.None;
        }

        return await context
            .ReadAsync<PublicationRevision>(Key(MafStateName.Consumed(Binding(input))), cancellationToken)
            .ConfigureAwait(false);
    }

    private async ValueTask ExecuteAsync(
        IReadOnlyList<int> selected,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (await StoppedAsync(context, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        int count = await context
            .ReadAsync<int>(Key(MafStateName.Count), cancellationToken)
            .ConfigureAwait(false);
        int next = count + 1;
        await context.WriteAsync(Key(MafStateName.Count), next, cancellationToken).ConfigureAwait(false);
        PublicationRevision outputRevision = await context
            .ReadAsync<PublicationRevision>(Key(MafStateName.OutputRevision), cancellationToken)
            .ConfigureAwait(false);
        outputRevision = outputRevision.Next();
        await context.WriteAsync(Key(MafStateName.OutputRevision), outputRevision, cancellationToken).ConfigureAwait(false);
        await ConsumeAsync(_current, context, cancellationToken).ConfigureAwait(false);

        List<MafStepInput> inputs = [];
        foreach (int index in selected.Distinct().Order())
        {
            inputs.Add(await MaterializeAsync(index, context, cancellationToken).ConfigureAwait(false));
        }

        await context
            .AddEventAsync(new WorkflowOutputEvent(new MafStepStarted(step, _instance), step.Id.Value), cancellationToken)
            .ConfigureAwait(false);

        MafStepRunResult result;
        try
        {
            result = await run(step, inputs, next, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = MafStepRunResult.Interrupted();
        }
        catch (Exception ex)
        {
            result = MafStepRunResult.Failed(ex.Message);
        }

        if (result.WasInterrupted)
        {
            return;
        }

        if (result.Message is not { } output)
        {
            await context
                .AddEventAsync(
                    new WorkflowOutputEvent(
                        new MafStepFailed(step, result.FailureReason ?? "步骤没有产出。", _instance),
                        step.Id.Value),
                    cancellationToken)
                .ConfigureAwait(false);
            await context.RequestHaltAsync().ConfigureAwait(false);
            return;
        }

        if (step.Emission == MafEmission.Once)
        {
            await context.WriteAsync(Key(MafStateName.Published), true, cancellationToken).ConfigureAwait(false);
        }

        MafStepMessage published = new(output.Step, [.. output.Outputs.Select(value => value with { Revision = outputRevision })])
        {
            Revision = outputRevision,
            Instance = _instance,
        };
        await context.SendMessageAsync(published, cancellationToken: cancellationToken).ConfigureAwait(false);
        await context
            .AddEventAsync(new WorkflowOutputEvent(new MafStepCompleted(step, _instance), step.Id.Value), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>外部激活只响应开始消息，消费后不再因上游消息重复执行。</summary>
    private async ValueTask ActivateAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        if (step.ExternalStart)
        {
            await context.WriteAsync(Key(MafStateName.Activated), false, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>启动时消费全部组的当前版本，避免同一版本重复驱动。开始来源版本由步骤首次执行统一消费，不单独记录。</summary>
    private async ValueTask ConsumeAsync(
        IReadOnlyList<MafStepInput> current,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        foreach (MafStepInput input in current.Where(input => input.UpstreamNode is not null))
        {
            PublicationRevision revision = await context
                .ReadAsync<PublicationRevision>(Key(MafStateName.Revision(Binding(input))), cancellationToken)
                .ConfigureAwait(false);
            await context
                .WriteAsync(Key(MafStateName.Consumed(Binding(input))), revision, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async ValueTask<bool> StoppedAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        int count = await context
            .ReadAsync<int>(Key(MafStateName.Count), cancellationToken)
            .ConfigureAwait(false);
        if (count >= step.MaxExecutions)
        {
            return true;
        }

        return step.Emission == MafEmission.Once
            && await context
                .ReadAsync<bool>(Key(MafStateName.Published), cancellationToken)
                .ConfigureAwait(false);
    }

    private async ValueTask<MafStepInput> MaterializeAsync(
        int index,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        MafStepInput input = _current[index];
        if (input.UpstreamNode is null)
        {
            return input;
        }

        string text = await context
            .ReadAsync<string>(Key(MafStateName.Text(Binding(input))), cancellationToken)
            .ConfigureAwait(false) ?? input.Text;
        MafContextValue[]? values = await context
            .ReadAsync<MafContextValue[]>(Key(MafStateName.Context(Binding(input))), cancellationToken)
            .ConfigureAwait(false);

        return input with
        {
            Text = text,
            Context = values is { Length: > 0 } ? values : input.Context,
        };
    }

    private static MafBindingKey Binding(MafStepInput input) =>
        new(input.Port, input.UpstreamNode, input.UpstreamPort);

    private MafStateKey Key(MafStateName name) =>
        MafStateKey.Instance(step.Id, _instance, name);
}