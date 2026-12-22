namespace Kuroe.Kernel.TaskModel.Contract;

/// <summary>任务状态的判定。</summary>
public static class TaskStates
{
    /// <summary>已走完或已终止，两者都不再自动推进。</summary>
    public static bool IsSettled(this TaskState state) => state is TaskState.Done or TaskState.Terminated;
}
