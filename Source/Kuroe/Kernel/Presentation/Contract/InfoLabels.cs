using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>库与宿主共用的状态与时间展示名。</summary>
public static class InfoLabels
{
    /// <summary>任务状态的展示名。</summary>
    public static string Of(TaskState state) => state.Label();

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
    public static string Of(ExecutionState state) => state.Label();

    /// <summary>耗时的展示名。</summary>
    public static string Elapsed(TimeSpan span) => span.TotalMinutes < 1
        ? $"{span.TotalSeconds:0}秒"
        : $"{(int)span.TotalMinutes}分{span.Seconds:00}秒";

    /// <summary>时刻的展示名，未发生时用占位。</summary>
    public static string Clock(DateTimeOffset? at) => at is null ? "—" : at.Value.ToLocalTime().ToString("HH:mm:ss");
}