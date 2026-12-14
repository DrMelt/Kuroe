using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.TaskModel.Persistence.Saving.Contract;

/// <summary>任务存档协调：接收变更标记，合并并写入存档。</summary>
public interface ITaskRecordCoordinator
{
    /// <summary>标记一个任务的状态已变并安排写盘。</summary>
    void MarkDirty(TaskId id);

    /// <summary>刷新全部待写任务。</summary>
    Task FlushAsync();

    /// <summary>立即写入指定任务，等待本次写入完成。</summary>
    Task FlushAsync(TaskId id);

    /// <summary>删除一个任务的存档，返回删除结果。</summary>
    ErrorOr<Success> Remove(TaskId id);
}
