using ExecutionSnapshot = Kuroe.Kernel.Execution.Shared.State.ExecutionSnapshot;
using Kuroe.Kernel.Execution.Shared.Usage;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>任务与执行快照到查询数据的映射。只读取快照与当前时间，不产生状态改动。</summary>
internal sealed class TaskInfoView(TimeProvider time)
{
    /// <summary>详情里最近呈现的记录数。</summary>
    private const int JournalLimit = 10;

    /// <summary>输入取值一行能看到的文本长度。</summary>
    private const int ValueLimit = 70;

    /// <summary>任务详情的结构化数据。</summary>
    public TaskDetailData TaskDetail(TaskSnapshot task) =>
        new(
            task.Id.Short,
            task.Title,
            task.State.ToString(),
            new TaskFlowData(task.View.Name, task.View.Kind, task.TotalSteps),
            [
                .. task.Inputs.Values.Select(input => new TaskInputData(
                    input.Port.ToString(),
                    input.Text)),
            ],
            [
                .. task.Pending.Select(pending => new TaskPendingData(
                    pending.Path,
                    pending.Kind.ToString(),
                    pending.Question)),
            ],
            [.. task.Executions.Select(execution => ExecutionSummary(task, execution))]);

    /// <summary>执行详情的结构化数据。</summary>
    public ExecutionDetailData ExecutionDetail(TaskSnapshot task, ExecutionSnapshot execution) =>
        new(
            execution.Id.Value,
            task.Id.Short,
            execution.Request.Step.ToString(),
            execution.State.ToString(),
            execution.Progress,
            execution.StartedAt is { } started ? InfoLabels.Clock(started) : null,
            execution.FinishedAt is { } finished ? InfoLabels.Clock(finished) : null,
            ElapsedSeconds(execution),
            Usage(execution.Usage),
            [
                .. execution.Request.Inputs.Select(value => new ExecutionInputData(
                    value.Port.ToString(),
                    value.Source,
                    OneLine(value.Text))),
            ],
            Process(execution.Journal, 0),
            execution.Failures.Count > 0 ? execution.Failures[0] : null);

    /// <summary>列表中的执行概况。</summary>
    private TaskExecutionData ExecutionSummary(TaskSnapshot task, ExecutionSnapshot execution) =>
        new(
            execution.Id.Value,
            task.RoundOf(execution),
            execution.State.ToString(),
            execution.Progress,
            Usage(execution.Usage),
            ElapsedSeconds(execution));

    /// <summary>执行耗时秒数。</summary>
    private double ElapsedSeconds(ExecutionSnapshot execution)
    {
        TimeSpan elapsed = (execution.FinishedAt ?? time.GetUtcNow()) - (execution.StartedAt ?? execution.CreatedAt);

        return Math.Round(elapsed.TotalSeconds, 2, MidpointRounding.ToZero);
    }

    /// <summary>用量数据。</summary>
    private static ExecutionUsageData Usage(ExecutionUsage usage) =>
        new(
            usage.RequestCount,
            usage.RequestsWithoutUsage,
            usage.Tokens.Input,
            usage.Tokens.Output,
            usage.Tokens.Total,
            usage.Tokens.CachedInput,
            usage.Tokens.Reasoning,
            usage.ContextTokens);

    /// <summary>过程记录数据，只取最近条目。</summary>
    private static ExecutionProcessData Process(IReadOnlyList<JournalEntry> entries, int dropped) =>
        new(
            dropped,
            [
                .. entries.TakeLast(JournalLimit).Select(entry => new ExecutionJournalData(
                    InfoLabels.Clock(entry.At),
                    entry.Level.ToString(),
                    entry.Label,
                    entry.Text)),
            ]);

    /// <summary>上下文内容压成一行并截断。</summary>
    private static string OneLine(string text)
    {
        string flat = text.Replace('\n', ' ').Replace('\r', ' ');

        return flat.Length <= ValueLimit ? flat : string.Concat(flat.AsSpan(0, ValueLimit), "…");
    }
}