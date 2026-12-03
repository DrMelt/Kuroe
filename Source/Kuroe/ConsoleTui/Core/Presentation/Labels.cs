using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>状态与时间的展示文案：全部取自 <see cref="InfoLabels"/>，展示层不自带文案也不判断状态含义。</summary>
internal static class Labels
{
    /// <summary>任务状态的展示名。</summary>
    public static string Of(TaskState state) => InfoLabels.Of(state);

    /// <summary>流程步骤状态的展示名。</summary>
    public static string Of(FlowItemState state) => InfoLabels.Of(state);

    /// <summary>执行状态的展示名。</summary>
    public static string Of(ExecutionState state) => InfoLabels.Of(state);

    /// <summary>时刻的展示名。</summary>
    public static string Clock(DateTimeOffset? at) => InfoLabels.Clock(at);

    /// <summary>耗时的展示名。</summary>
    public static string Elapsed(TimeSpan span) => InfoLabels.Elapsed(span);
}