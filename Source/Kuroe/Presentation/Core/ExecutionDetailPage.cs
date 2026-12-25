using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>执行详情页的构建器：只负责这一页的段落、命令、下级页、页名与命令上下文。
/// 基础段给通用执行信息，执行器自己的数据由解码后的执行报告给出表现段，不按节点种类判断。
/// 下级页为上游执行，命令为停止该执行，任务与执行快照进入命令上下文。</summary>
/// <param name="tasks">任务快照的只读查询面。</param>
/// <param name="now">读取页面时取当前时刻，用于计算未收口执行的耗时。</param>
public sealed class ExecutionDetailPage(IClientTasks tasks, Func<DateTimeOffset> now)
{
    /// <summary>按任务键与末级执行标识取一页执行详情，标识无法定位时给未接入提示。</summary>
    /// <param name="taskKey">任务键。</param>
    /// <param name="key">执行详情页的标识。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(
        string taskKey,
        string key,
        CancellationToken cancellationToken = default)
    {
        if (!PageKeys.TryExecution(key, out ExecutionId execution) || !TaskId.TryParse(taskKey, out TaskId taskId))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = await tasks.FindAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            return PageFallbacks.Failure(found.ErrorsOrEmptyList);
        }

        TaskSnapshot owner = found.Value;
        ExecutionSnapshot? snapshot = owner.Executions.FirstOrDefault(candidate => candidate.Id == execution);
        if (snapshot is null)
        {
            return PageFallbacks.Failure(
                [Error.NotFound(FlowErrorCodes.ExecutionNotFound, $"没有执行 #{execution.Value}。")]);
        }

        IReadOnlyList<PageSegment> segments = ExecutionDetail.Segments(owner, snapshot, now());

        return new PageDocument(new PageContent.BlockPage(segments))
        {
            Commands = TaskCommands.OfExecution(snapshot),
            Children = Upstreams(owner, snapshot),
            Name = Labels.ExecutionPage(snapshot.Id, snapshot.Request.Step.Value),
            WatchesTaskChanges = true,
            Context = new PageCommandContext { Task = owner, Execution = snapshot },
        };
    }

    /// <summary>执行详情的下级页：上游执行，从同一份任务快照定位，避免多次读取造成快照不一致。</summary>
    private static IReadOnlyList<PageDescriptor> Upstreams(TaskSnapshot task, ExecutionSnapshot execution)
    {
        if (execution.ContinuedFrom is not { } upstream)
        {
            return [];
        }

        ExecutionSnapshot? found = task.Executions.FirstOrDefault(candidate => candidate.Id == upstream);
        string name = found is not null
            ? Labels.ExecutionPage(upstream, found.Request.Step.Value)
            : upstream.ToString();

        return [new PageDescriptor(PageKeys.Execution(upstream), name, [])];
    }
}
