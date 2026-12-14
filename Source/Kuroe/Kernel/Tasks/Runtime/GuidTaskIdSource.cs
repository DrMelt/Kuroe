using Kuroe.Kernel.Tasks.Contract;

namespace Kuroe.Kernel.Tasks.Runtime;

/// <summary>按时间有序的唯一键生成任务标识，进程间不重复。</summary>
public sealed class GuidTaskIdSource : ITaskIdSource
{
    /// <inheritdoc/>
    public TaskId NextId() => TaskId.New();
}
