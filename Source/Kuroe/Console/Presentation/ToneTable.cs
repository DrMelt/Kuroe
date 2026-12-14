using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Notice;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>语义到色调的唯一映射：状态类与层级都在这里给色，展示层不另判含义。</summary>
internal static class ToneTable
{
    /// <summary>任务状态的色调。</summary>
    public static Tone Of(TaskState state) => state switch
    {
        TaskState.Done => Tone.Success,
        TaskState.Running => Tone.Running,
        TaskState.Blocked or TaskState.Paused => Tone.Warning,
        _ => Tone.Hint,
    };

    /// <summary>流程步骤或分组状态的色调。</summary>
    public static Tone Of(FlowItemState state) => state switch
    {
        FlowItemState.Done => Tone.Success,
        FlowItemState.Running => Tone.Running,
        FlowItemState.Blocked => Tone.Warning,
        _ => Tone.Hint,
    };

    /// <summary>执行状态的色调。</summary>
    public static Tone Of(ExecutionState state) => state switch
    {
        ExecutionState.Succeeded => Tone.Success,
        ExecutionState.Failed => Tone.Error,
        ExecutionState.Interrupted => Tone.Warning,
        ExecutionState.Running or ExecutionState.Queued => Tone.Running,
        _ => Tone.Hint,
    };

    /// <summary>过程记录级别的色调。</summary>
    public static Tone Of(ProcessRecordLevel level) => level switch
    {
        ProcessRecordLevel.Error => Tone.Error,
        ProcessRecordLevel.Warning => Tone.Warning,
        _ => Tone.Normal,
    };

    /// <summary>通知级别的色调。</summary>
    public static Tone Of(NoticeLevel level) => level switch
    {
        NoticeLevel.Error => Tone.Error,
        NoticeLevel.Warning => Tone.Warning,
        _ => Tone.Hint,
    };

    /// <summary>色调对应的终端颜色名。</summary>
    public static ToneColor ColorOf(Tone tone) => tone switch
    {
        Tone.Success => ToneColor.Green,
        Tone.Running or Tone.Key => ToneColor.Blue,
        Tone.Warning => ToneColor.Yellow,
        Tone.Error => ToneColor.Red,
        Tone.Hint => ToneColor.Grey,
        Tone.Page => ToneColor.Aqua,
        Tone.Section => ToneColor.White,
        Tone.Menu => ToneColor.Magenta,
        Tone.Input => ToneColor.Cyan,
        _ => ToneColor.Default,
    };
}