using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.Application.Contract;

namespace Kuroe.Presentation.Tests;

/// <summary>任务查询替身：按用例给出的任务与执行快照返回，其余查询按找不到处理。</summary>
public sealed class StubTaskReader(params TaskSnapshot[] snapshots) : ITaskReader
{
    /// <summary>任务与执行配对查询的错误码，取生产错误码常量。</summary>
    public const string NotFoundCode = FlowErrorCodes.ExecutionNotFound;

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Find(TaskId id) =>
        snapshots.FirstOrDefault(snapshot => snapshot.Id == id) is { } found
            ? found
            : [Error.NotFound(NotFoundCode, $"没有任务 {id}。")];

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> FindByReference(string reference) =>
        snapshots.FirstOrDefault(snapshot => snapshot.Id.MatchesShort(reference)) is { } found
            ? found
            : [Error.NotFound(NotFoundCode, $"没有任务 {reference}。")];

    /// <inheritdoc/>
    public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) =>
        Owned(id) is { } owned
            ? owned.Execution
            : [Error.NotFound(NotFoundCode, $"没有执行 {id}。")];

    /// <inheritdoc/>
    public ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id) =>
        Owned(id) is { } owned
            ? owned
            : [Error.NotFound(NotFoundCode, $"没有执行 {id}。")];

    /// <inheritdoc/>
    public IReadOnlyList<ExecutionSnapshot> LiveExecutions() =>
        [.. snapshots.SelectMany(snapshot => snapshot.Executions).Where(execution => execution.State.IsLive())];

    /// <inheritdoc/>
    public IReadOnlyList<TaskSnapshot> Snapshots() => snapshots;

    /// <inheritdoc/>
    public IReadOnlyList<TaskSummary> Summaries() => [.. snapshots.Select(snapshot => snapshot.Summary)];

    /// <summary>按执行号在全部任务里找出该执行与归属任务。</summary>
    private (TaskSnapshot Task, ExecutionSnapshot Execution)? Owned(ExecutionId id)
    {
        foreach (TaskSnapshot snapshot in snapshots)
        {
            if (snapshot.Executions.FirstOrDefault(execution => execution.Id == id) is { } found)
            {
                return (snapshot, found);
            }
        }

        return null;
    }
}
