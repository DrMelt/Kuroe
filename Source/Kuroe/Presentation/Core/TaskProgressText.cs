using Kuroe.Application.Contract;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>任务进度的展示文案：步骤前沿、在跑执行数与当前活动只在这里拼法。</summary>
public static class TaskProgressText
{
    /// <summary>步骤前沿：最远已完成步骤的位置与步骤总数。</summary>
    /// <param name="task">任务快照。</param>
    public static string Steps(TaskSnapshot task) => $"步骤 {task.ProgressSteps}/{task.TotalSteps}";

    /// <summary>步骤前沿：最远已完成步骤的位置与步骤总数，取列表概要。</summary>
    /// <param name="task">任务概要。</param>
    public static string Steps(TaskSummary task) => $"步骤 {task.ProgressSteps}/{task.TotalSteps}";

    /// <summary>步骤前沿与在跑执行数。</summary>
    /// <param name="task">任务快照。</param>
    public static string WithLive(TaskSnapshot task) =>
        $"{Steps(task)} · {task.LiveExecutions} 个执行在跑";

    /// <summary>当前活动：第一个有活动的在跑执行给出节点与活动，没有时为空。</summary>
    /// <param name="task">任务快照。</param>
    public static string? Activity(TaskSnapshot task)
    {
        ExecutionSnapshot? live = task.Executions.FirstOrDefault(execution =>
            execution.State.IsLive() && execution.Progress.Length > 0);

        return live is null ? null : $"{live.Request.Step.Value} · {Truncation.Marked(live.Progress, Truncation.ActivityLimit)}";
    }

    /// <summary>当前活动字段的取值与色调，没有活动时给占位。</summary>
    /// <param name="task">任务快照。</param>
    public static (string Text, Tone Tone) Current(TaskSnapshot task) =>
        Activity(task) is { } activity ? (activity, Tone.Running) : ("—", Tone.Hint);

    /// <summary>任务摘要：状态、步骤前沿、在跑执行数与当前活动。</summary>
    /// <param name="task">任务快照。</param>
    public static string Summary(TaskSnapshot task) =>
        $"{Labels.Of(task.State)} · {WithLive(task)} · 当前 {Current(task).Text}";
}