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
    private const string TextPrefix = "text:";
    private const string FiresPrefix = "fires:";
    private const string ContextPrefix = "context:";
    private const string SeenPrefix = "seen:";
    private const string RevisionPrefix = "rev:";
    private const string ConsumedPrefix = "use:";

    private IReadOnlyList<MafStepInput> _current = [];

    private int _round;

    private string InputScope => MafStateKey.InputScope(step.Id);

    private string MetaScope => MafStateKey.MetaScope(step.Id);

    [SendsMessage(typeof(MafStepMessage))]
    public override async ValueTask HandleAsync(
        MafStepMessage message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MafStepInput> current = plans(message.Outputs);
        _current = current;
        _round = await RoundAsync(context, cancellationToken).ConfigureAwait(false);
        if (step.ExternalStart && message.Step == MafStartExecutor.StartStepId)
        {
            await context.QueueStateUpdateAsync(ActivatedKey(_round), true, MetaScope, cancellationToken).ConfigureAwait(false);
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

            string key = Key(input);
            MafContextValue[] values = [.. output.Context];
            await context.QueueStateUpdateAsync(TextKey(key), output.Text, InputScope, cancellationToken).ConfigureAwait(false);
            await context.QueueStateUpdateAsync(FiresKey(key), output.Fires, InputScope, cancellationToken).ConfigureAwait(false);
            await context.QueueStateUpdateAsync(ContextKey(key), values, InputScope, cancellationToken).ConfigureAwait(false);
            await context.QueueStateUpdateAsync(RevisionKey(key), output.Revision > 0 ? output.Revision : 1, InputScope, cancellationToken).ConfigureAwait(false);
            await context.QueueStateUpdateAsync(SeenKey(key), true, InputScope, cancellationToken).ConfigureAwait(false);
        }
    }

    protected override async ValueTask OnMessageDeliveryFinishedAsync(
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MafStepInput> current = _current;
        bool activated = !step.ExternalStart
            || await context.ReadStateAsync<bool>(ActivatedKey(_round), MetaScope, cancellationToken).ConfigureAwait(false);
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
                .ReadStateAsync<bool>(SeenKey(Key(input)), InputScope, cancellationToken)
                .ConfigureAwait(false);
            if (!seen)
            {
                continue;
            }

            bool fires = await context
                .ReadStateAsync<bool>(FiresKey(Key(input)), InputScope, cancellationToken)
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
            .ReadStateAsync<int>(MafStateKey.ExecutionCount(_round), MetaScope, cancellationToken)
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
                long revision = await RevisionAsync(input, count, context, cancellationToken).ConfigureAwait(false);
                long consumed = await ConsumedAsync(input, context, cancellationToken).ConfigureAwait(false);
                if (revision > consumed)
                {
                    return group;
                }
            }
        }

        return null;
    }

    /// <summary>输入来源的当前版本：上游取发布版本，开始来源在步骤首次执行前取任务启动版本。</summary>
    private async ValueTask<long> RevisionAsync(
        MafStepInput input,
        int executions,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (input.UpstreamNode is null)
        {
            return executions == 0 ? 1 : 0;
        }

        return Math.Max(
            await context
                .ReadStateAsync<long>(RevisionKey(Key(input)), InputScope, cancellationToken)
                .ConfigureAwait(false),
            1);
    }

    /// <summary>输入来源的已消费版本：开始来源由首次执行统一消费，不单独记录。</summary>
    private async ValueTask<long> ConsumedAsync(
        MafStepInput input,
        IWorkflowContext context,
        CancellationToken cancellationToken)
    {
        if (input.UpstreamNode is null)
        {
            return 0;
        }

        return await context
            .ReadStateAsync<long>(ConsumedKey(Key(input), _round), InputScope, cancellationToken)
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
            .ReadStateAsync<int>(MafStateKey.ExecutionCount(_round), MetaScope, cancellationToken)
            .ConfigureAwait(false);
        int next = count + 1;
        await context.QueueStateUpdateAsync(MafStateKey.ExecutionCount(_round), next, MetaScope, cancellationToken).ConfigureAwait(false);
        int outputRevision = await context
            .ReadStateAsync<int>(MafStateKey.OutputRevision, MetaScope, cancellationToken)
            .ConfigureAwait(false) + 1;
        await context.QueueStateUpdateAsync(MafStateKey.OutputRevision, outputRevision, MetaScope, cancellationToken).ConfigureAwait(false);
        await ConsumeAsync(_current, context, cancellationToken).ConfigureAwait(false);

        List<MafStepInput> inputs = [];
        foreach (int index in selected.Distinct().Order())
        {
            inputs.Add(await MaterializeAsync(index, context, cancellationToken).ConfigureAwait(false));
        }

        await context
            .AddEventAsync(new WorkflowOutputEvent(new MafStepStarted(step), step.Id.Value), cancellationToken)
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
                        new MafStepFailed(step, result.FailureReason ?? "步骤没有产出。"),
                        step.Id.Value),
                    cancellationToken)
                .ConfigureAwait(false);
            await context.RequestHaltAsync().ConfigureAwait(false);
            return;
        }

        if (step.Emission == MafEmission.Once)
        {
            await context.QueueStateUpdateAsync(MafStateKey.Published(_round), true, MetaScope, cancellationToken).ConfigureAwait(false);
        }

        MafStepMessage published = new(output.Step, [.. output.Outputs.Select(value => value with { Revision = outputRevision })])
        {
            Revision = outputRevision,
        };
        await context.SendMessageAsync(published, cancellationToken: cancellationToken).ConfigureAwait(false);
        await context
            .AddEventAsync(new WorkflowOutputEvent(new MafStepCompleted(step), step.Id.Value), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>外部激活只响应开始消息，消费后不再因上游消息重复执行。</summary>
    private async ValueTask ActivateAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        if (step.ExternalStart)
        {
            await context.QueueStateUpdateAsync(ActivatedKey(_round), false, MetaScope, cancellationToken).ConfigureAwait(false);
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
            long revision = await context
                .ReadStateAsync<long>(RevisionKey(Key(input)), InputScope, cancellationToken)
                .ConfigureAwait(false);
            await context
                .QueueStateUpdateAsync(ConsumedKey(Key(input), _round), revision, InputScope, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async ValueTask<bool> StoppedAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        int count = await context
            .ReadStateAsync<int>(MafStateKey.ExecutionCount(_round), MetaScope, cancellationToken)
            .ConfigureAwait(false);
        if (count >= step.MaxExecutions)
        {
            return true;
        }

        return step.Emission == MafEmission.Once
            && await context
                .ReadStateAsync<bool>(MafStateKey.Published(_round), MetaScope, cancellationToken)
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
            .ReadStateAsync<string>(TextKey(Key(input)), InputScope, cancellationToken)
            .ConfigureAwait(false) ?? input.Text;
        MafContextValue[]? values = await context
            .ReadStateAsync<MafContextValue[]>(ContextKey(Key(input)), InputScope, cancellationToken)
            .ConfigureAwait(false);

        return input with
        {
            Text = text,
            Context = values is { Length: > 0 } ? values : input.Context,
        };
    }

    /// <summary>输入绑定的状态键：目标端口、来源步骤与来源端口确定一条绑定。</summary>
    private static string Key(MafStepInput input) =>
        MafStateKey.Binding(
            input.Port.Value,
            input.UpstreamNode?.Value ?? string.Empty,
            input.UpstreamPort?.Value ?? string.Empty);

    private static string TextKey(string binding) => $"{TextPrefix}{binding}";

    private static string FiresKey(string binding) => $"{FiresPrefix}{binding}";

    private static string ContextKey(string binding) => $"{ContextPrefix}{binding}";

    private static string SeenKey(string binding) => $"{SeenPrefix}{binding}";

    private static string RevisionKey(string binding) => $"{RevisionPrefix}{binding}";

    private static string ConsumedKey(string binding, int round) => $"{ConsumedPrefix}{round}:{binding}";

    /// <summary>当前实例轮次：父容器 Trigger 门控来源的发布版本。</summary>
    private async ValueTask<int> RoundAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        if (step.ParentContainer is not { } container || step.ParentGateSource is not { } gate)
        {
            return 0;
        }

        long revision = await context
            .ReadStateAsync<long>(MafStateKey.Revision(gate.Value), MafStateKey.InputScope(container), cancellationToken)
            .ConfigureAwait(false);

        return revision > int.MaxValue ? int.MaxValue : (int)revision;
    }

    private static string ActivatedKey(int round) => $"activated:{round}";
}