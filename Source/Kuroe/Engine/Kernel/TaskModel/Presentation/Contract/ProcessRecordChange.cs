using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.TaskModel.Presentation.Contract;

/// <summary>任务记录条目的一次变化：条目位置、写入后的条目、本次增量与是否新增。
/// 增量只对连续文本条目有意义，离散条目的增量为空。</summary>
/// <param name="Task">所属任务号。</param>
/// <param name="Index">条目在任务记录中的位置。</param>
/// <param name="Entry">写入后的完整条目。</param>
/// <param name="Delta">本次到达的增量，离散条目为空。</param>
/// <param name="Added">是否新建条目。</param>
public sealed record ProcessRecordChange(
    TaskId Task,
    int Index,
    ProcessRecordEntry Entry,
    string Delta,
    bool Added);
