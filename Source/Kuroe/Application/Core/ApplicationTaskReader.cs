using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using CoreReader = Kuroe.Kernel.TaskModel.Presentation.Contract.ITaskReader;
using CoreTaskSnapshot = Kuroe.Kernel.TaskModel.Presentation.Contract.TaskSnapshot;
using CoreExecutionSnapshot = Kuroe.Kernel.Execution.Contract.State.ExecutionSnapshot;

namespace Kuroe.Application;

/// <summary>任务查询面的代码接口实现：把核心快照映射为代码接口视图，执行报告随映射一并解码。</summary>
internal sealed class ApplicationTaskReader(CoreReader reader, SnapshotMapper mapper) : ITaskReader
{
    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Find(TaskId id) => Map(reader.Find(new Kernel.TaskModel.Contract.TaskId(id.Value)));

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> FindByReference(string reference) => Map(reader.FindByReference(reference));

    /// <inheritdoc/>
    public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) =>
        MapExecution(reader.FindExecution(new Kernel.Execution.Contract.Identity.ExecutionId(id.Value)));

    /// <inheritdoc/>
    public ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id)
    {
        ErrorOr<(CoreTaskSnapshot Task, CoreExecutionSnapshot Execution)> found =
            reader.FindOwnedExecution(new Kernel.Execution.Contract.Identity.ExecutionId(id.Value));

        return found.IsError
            ? found.ErrorsOrEmptyList
            : (mapper.Task(found.Value.Task), mapper.Execution(found.Value.Execution));
    }

    /// <inheritdoc/>
    public IReadOnlyList<ExecutionSnapshot> LiveExecutions() =>
        [.. reader.LiveExecutions().Select(mapper.Execution)];

    /// <inheritdoc/>
    public IReadOnlyList<TaskSnapshot> Snapshots() => [.. reader.Snapshots().Select(mapper.Task)];

    /// <inheritdoc/>
    public IReadOnlyList<TaskSummary> Summaries() => [.. reader.Summaries().Select(SnapshotMapper.Summary)];

    private ErrorOr<TaskSnapshot> Map(ErrorOr<CoreTaskSnapshot> found) =>
        found.IsError ? found.ErrorsOrEmptyList : mapper.Task(found.Value);

    private ErrorOr<ExecutionSnapshot> MapExecution(ErrorOr<CoreExecutionSnapshot> found) =>
        found.IsError ? found.ErrorsOrEmptyList : mapper.Execution(found.Value);
}
