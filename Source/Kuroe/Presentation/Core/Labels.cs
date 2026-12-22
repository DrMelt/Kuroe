using Kuroe.Application.Contract;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>状态与时间的展示文案：页面段的拼法、等待种类名、执行当前活动的拼法与字段标签在此集中一处。</summary>
public static class Labels
{
    /// <summary>任务状态的展示名。</summary>
    public static string Of(TaskState state) => state switch
    {
        TaskState.Running => "执行中",
        TaskState.Blocked => "已阻塞",
        TaskState.Paused => "已暂停",
        TaskState.Done => "已完成",
        TaskState.Terminated => "已终止",
        _ => state.ToString(),
    };

    /// <summary>流程步骤或分组状态的展示名。</summary>
    public static string Of(FlowItemState state) => state switch
    {
        FlowItemState.Pending => "待执行",
        FlowItemState.Running => "执行中",
        FlowItemState.Blocked => "已阻塞",
        FlowItemState.Done => "已完成",
        FlowItemState.Canceled => "已取消",
        _ => state.ToString(),
    };

    /// <summary>执行状态的展示名。</summary>
    public static string Of(ExecutionState state) => state switch
    {
        ExecutionState.Queued => "排队中",
        ExecutionState.Running => "执行中",
        ExecutionState.Succeeded => "已完成",
        ExecutionState.Failed => "失败",
        ExecutionState.Interrupted => "已中断",
        _ => state.ToString(),
    };

    /// <summary>等待种类的展示名。</summary>
    public static string Of(PendingStepKind kind) =>
        kind == PendingStepKind.Approve ? "待批准" : "待输入";

    /// <summary>执行状态的展示名：未收口且带当前活动时在状态后附上，拼法只在这里出现。
    /// 活动本身由过程记录给出，展示层只拼接，不判定它属于工具调用还是思考与输出。</summary>
    /// <param name="state">执行状态。</param>
    /// <param name="progress">过程记录给出的当前活动，为空表示此刻没有活动。</param>
    public static string Activity(ExecutionState state, string? progress) =>
        state.IsLive() && progress is { Length: > 0 } activity
            ? $"{Of(state)}（{Truncation.Marked(activity, Truncation.ActivityLimit)}）"
            : Of(state);

    /// <summary>时刻的展示名。</summary>
    public static string Clock(DateTimeOffset? at) => at is null ? "—" : at.Value.ToLocalTime().ToString("HH:mm:ss");

    /// <summary>耗时的展示名。</summary>
    public static string Elapsed(TimeSpan span) => span.TotalMinutes < 1
        ? $"{span.TotalSeconds:0}秒"
        : $"{(int)span.TotalMinutes}分{span.Seconds:00}秒";

    /// <summary>任务页面的段名：任务短键与标题。</summary>
    /// <param name="task">任务号。</param>
    /// <param name="title">任务标题。</param>
    public static string TaskPage(TaskId task, string title) => $"{task.DisplayKey} {title}";

    /// <summary>执行页面的段名：执行号与节点。</summary>
    /// <param name="execution">执行号。</param>
    /// <param name="node">该执行的步骤路径。</param>
    public static string ExecutionPage(ExecutionId execution, string node) => $"{execution} {node}";
}
