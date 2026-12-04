using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页面上命令的可用性判定：按任务状态、待处理项与阻塞节点决定推进类命令的出现与消失，
/// 改标题不改变任务进展，凡任务概览一律给出，判定条件与旧入口一致，文案与色调不在这一层。</summary>
internal static class TaskCommands
{
    /// <summary>任务页面的命令。</summary>
    /// <param name="task">正在展示的任务快照。</param>
    public static IReadOnlyList<PageCommand> Of(TaskSnapshot task)
    {
        List<PageCommand> commands = [];
        AddProgressActions(commands, task);

        // 改标题不属于推进类动作，已完成与已终止的任务同样可以改，与旧入口一致
        commands.Add(PageCommand.RenameTask);

        return commands;
    }

    /// <summary>执行详情页面的命令：还在跑的执行可以停止。</summary>
    /// <param name="execution">正在展示的执行快照。</param>
    public static IReadOnlyList<PageCommand> OfExecution(ExecutionSnapshot execution) =>
        execution.StartedAt is not null && execution.State.IsLive()
            ? [PageCommand.StopExecution]
            : [];

    /// <summary>按任务状态与待处理项给出推进类命令，顺序与旧入口一致。已完成与已终止的任务没有推进类动作。</summary>
    private static void AddProgressActions(List<PageCommand> commands, TaskSnapshot task)
    {
        if (task.State is TaskState.Done or TaskState.Terminated)
        {
            return;
        }

        if (task.State == TaskState.Paused)
        {
            commands.Add(PageCommand.ResumeTask);
            if (Blocked(task))
            {
                commands.Add(PageCommand.RerunBlocked);
            }

            commands.Add(PageCommand.StopTask);

            return;
        }

        // 等待与阻塞可以并存，任务级状态只表达阻塞，命令按节点的实际停留各自给出
        if (PendingOf(task, PendingStepKind.Approve))
        {
            commands.Add(PageCommand.ApprovePending);
        }

        if (PendingOf(task, PendingStepKind.Input))
        {
            commands.Add(PageCommand.AnswerPending);
        }

        if (Blocked(task))
        {
            if (task.View.Steps.Any(step => step.CanRestore))
            {
                commands.Add(PageCommand.ResumeTask);
            }

            commands.Add(PageCommand.RerunBlocked);
        }

        commands.Add(PageCommand.PauseTask);
        commands.Add(PageCommand.StopTask);
    }

    /// <summary>是否有该等待种类的待处理项。</summary>
    private static bool PendingOf(TaskSnapshot task, PendingStepKind kind) =>
        task.Pending.Any(step => step.Kind == kind);

    /// <summary>是否有被阻塞的步骤。</summary>
    private static bool Blocked(TaskSnapshot task) =>
        task.View.Steps.Any(step => step.State == FlowItemState.Blocked);
}