using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>任务类命令的结果文案：成功时每个动作只写一行，文案只在这里出现。</summary>
internal static class TaskResults
{
    /// <summary>提交成功。</summary>
    /// <param name="task">已提交的任务快照。</param>
    public static string Submitted(TaskSnapshot task) =>
        $"已提交 {task.Id}（流程 {task.View.Name}），{task.LiveExecutions} 个执行已启动。";

    /// <summary>清理完成。</summary>
    /// <param name="count">被清掉的任务数。</param>
    public static string Cleared(int count) => $"已清理 {count} 个任务。";

    /// <summary>改标题成功。</summary>
    /// <param name="task">任务号。</param>
    public static string Renamed(TaskId task) => $"{task} 的标题已改。";

    /// <summary>暂停成功。</summary>
    /// <param name="task">任务号。</param>
    public static string Paused(TaskId task) => $"{task} 已暂停。";

    /// <summary>恢复成功。</summary>
    /// <param name="task">任务号。</param>
    public static string Resumed(TaskId task) => $"{task} 已恢复。";

    /// <summary>重新执行被阻塞节点成功。</summary>
    /// <param name="task">任务号。</param>
    public static string Rerun(TaskId task) => $"{task} 已重新执行被阻塞的节点。";

    /// <summary>终止任务成功。</summary>
    /// <param name="task">任务号。</param>
    public static string StoppedTask(TaskId task) => $"{task} 已终止。";

    /// <summary>停止执行成功。</summary>
    /// <param name="execution">执行号的展示形式。</param>
    public static string StoppedExecution(string execution) => $"{execution} 已停止。";
}