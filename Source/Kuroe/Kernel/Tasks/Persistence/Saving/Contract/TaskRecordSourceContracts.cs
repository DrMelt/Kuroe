using ErrorOr;
using Kuroe.Kernel.Tasks.Presentation.Contract;
using Kuroe.Kernel.Tasks.Records.Contract;
using Kuroe.Kernel.Tasks.Contract;

namespace Kuroe.Kernel.Tasks.Persistence.Saving.Contract;

/// <summary>按任务号捕获存档的运行时端口。由运行时实现查找、加锁与状态读取。</summary>
public interface ITaskRecordSource : ITaskChangeSource
{
    /// <summary>捕获任务存档。任务不存在时返回未找到，存在但捕获失败时返回错误。</summary>
    TaskRecordCaptureResult Capture(TaskId id);
}

/// <summary>一次存档捕获的结果。</summary>
public readonly record struct TaskRecordCaptureResult(
    bool Found,
    ErrorOr<TaskRecord> Record);
