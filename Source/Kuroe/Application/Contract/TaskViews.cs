using Kuroe.Application.Model;
using ErrorOr;

namespace Kuroe.Application.Contract;

/// <summary>任务索引的只读查询面。</summary>
public interface ITaskReader
{
    /// <summary>按任务键取任务快照，不存在时返回错误。</summary>
    ErrorOr<TaskSnapshot> Find(TaskId id);

    /// <summary>按完整键或末尾短键取任务快照。</summary>
    ErrorOr<TaskSnapshot> FindByReference(string reference);

    /// <summary>按执行号取执行快照。</summary>
    ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id);

    /// <summary>按执行号取执行与归属任务的快照。</summary>
    ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id);

    /// <summary>在跑的执行，含排队中的。</summary>
    IReadOnlyList<ExecutionSnapshot> LiveExecutions();

    /// <summary>全部任务的快照。</summary>
    IReadOnlyList<TaskSnapshot> Snapshots();

    /// <summary>全部任务的概要，按创建时间，不映射执行与执行报告。</summary>
    IReadOnlyList<TaskSummary> Summaries();
}

/// <summary>一个任务存档的加载失败。</summary>
public sealed record TaskLoadFailure(
    TaskId? Task,
    string Source,
    IReadOnlyList<Error> Errors);

/// <summary>一次启动加载的报告：已加载任务的任务号、由其他实例持有的任务号与加载失败。</summary>
public sealed record TaskLoadReport(
    IReadOnlyList<TaskId> Loaded,
    IReadOnlyList<TaskId> Busy,
    IReadOnlyList<TaskLoadFailure> Failures)
{
    /// <summary>合并同一进程内多个任务域的加载报告。</summary>
    public TaskLoadReport Merge(TaskLoadReport other) =>
        new(
            [.. Loaded, .. other.Loaded],
            [.. Busy, .. other.Busy],
            [.. Failures, .. other.Failures]);
}
