using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>任务概览页的构建器：只负责这一页的段落、命令、下级页、页名与命令上下文，
/// 页面定位与分派由内容来源承担。命令按任务状态与待处理项给出，下级页为各执行详情与两个只读页。</summary>
/// <param name="tasks">任务快照的只读查询面。</param>
/// <param name="now">读取页面时取当前时刻，用于计算未收口执行的耗时。</param>
public sealed class TaskOverviewPage(IClientTasks tasks, Func<DateTimeOffset> now)
{
    /// <summary>按任务号取一页任务概览，任务不存在时给错误段。</summary>
    /// <param name="taskKey">任务键。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(string taskKey, CancellationToken cancellationToken = default)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = await tasks.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            return PageFallbacks.Failure(found.ErrorsOrEmptyList);
        }

        TaskSnapshot task = found.Value;

        return new PageDocument(new PageContent.BlockPage(
            TaskOverview.Segments(task, now())))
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
