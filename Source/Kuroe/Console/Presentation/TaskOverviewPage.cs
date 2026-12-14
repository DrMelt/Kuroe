using ErrorOr;
using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>任务概览页的构建器：只负责这一页的段落、命令、下级页、页名与命令上下文，
/// 页面定位与分派由内容来源承担。命令按任务状态与待处理项给出，下级页为各执行详情与两个只读页。</summary>
/// <param name="tasks">任务快照的只读查询面。</param>
/// <param name="time">取当前时刻以算未收口执行的耗时。</param>
internal sealed class TaskOverviewPage(ITaskReader tasks, TimeProvider time)
{
    /// <summary>按任务号取一页任务概览，任务不存在时给错误段。</summary>
    /// <param name="taskKey">任务键。</param>
    public PageDocument Read(string taskKey)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = tasks.Find(id);
        if (found.IsError)
        {
            return PageFallbacks.Failure(found.ErrorsOrEmptyList);
        }

        TaskSnapshot task = found.Value;

        return new PageDocument(new PageViewModel.BlockPage(
            TaskOverview.Segments(task, time.GetUtcNow())))
        {
            Commands = TaskCommands.Of(task),
            Children = Children(task),
            Name = Labels.TaskPage(task.Id, task.Title),
            WatchesTaskChanges = true,
            Context = new PageCommandContext { Task = task },
        };
    }

    /// <summary>任务概览的下级页：各执行详情，以及节点树与过程记录两个只读页。</summary>
    private static IReadOnlyList<PageDescriptor> Children(TaskSnapshot task) =>
    [
        .. task.Executions
            .OrderBy(execution => execution.Id.Value)
            .Select(execution => new PageDescriptor(
                PageKeys.Execution(execution.Id),
                Labels.ExecutionPage(execution.Id, execution.Request.Step.Value),
                [])),
        new PageDescriptor(PageKeys.TreeNode(task.Id), PageNames.NodeTree, []) { ReadOnly = true },
        new PageDescriptor(PageKeys.Records(task.Id), PageNames.Records, []) { ReadOnly = true },
    ];
}