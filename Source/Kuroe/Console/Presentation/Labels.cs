using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>状态与时间的展示文案：全部取自 <see cref="InfoLabels"/>，展示层不自带文案也不判断状态含义。
/// 页面段的拼法、等待种类名、执行当前活动的拼法与字段标签在此集中一处。</summary>
internal static class Labels
{
    /// <summary>任务状态的展示名。</summary>
    public static string Of(TaskState state) => InfoLabels.Of(state);

    /// <summary>流程步骤状态的展示名。</summary>
    public static string Of(FlowItemState state) => InfoLabels.Of(state);

    /// <summary>执行状态的展示名。</summary>
    public static string Of(ExecutionState state) => InfoLabels.Of(state);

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
    public static string Clock(DateTimeOffset? at) => InfoLabels.Clock(at);

    /// <summary>耗时的展示名。</summary>
    public static string Elapsed(TimeSpan span) => InfoLabels.Elapsed(span);

    /// <summary>请求次数的展示名。</summary>
    public static string Requests(Kernel.Execution.Shared.Usage.ExecutionUsage usage) =>
        InfoLabels.Requests(usage);

    /// <summary>token 用量的展示条目。</summary>
    public static IReadOnlyList<(string Label, string Value)> TokenEntries(
        Kernel.Execution.Shared.Usage.ExecutionUsage usage) => InfoLabels.TokenEntries(usage);

    /// <summary>上下文的展示名。</summary>
    public static string Context(Kernel.Execution.Shared.Usage.ExecutionUsage usage) =>
        InfoLabels.Context(usage);

    /// <summary>任务页面的段名：任务短键与标题。</summary>
    /// <param name="task">任务号。</param>
    /// <param name="title">任务标题。</param>
    public static string TaskPage(TaskId task, string title) => $"{task.Short} {title}";

    /// <summary>执行页面的段名：执行号与节点。</summary>
    /// <param name="execution">执行号。</param>
    /// <param name="node">该执行的步骤路径。</param>
    public static string ExecutionPage(ExecutionId execution, string node) => $"{execution} {node}";
}