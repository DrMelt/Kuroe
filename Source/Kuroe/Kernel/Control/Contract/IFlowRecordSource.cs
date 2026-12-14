using Kuroe.Kernel.TaskModel.Record.Contract;

namespace Kuroe.Kernel.Control.Contract;

/// <summary>流程存档捕获：流程记录。要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
public interface IFlowRecordSource
{
    /// <summary>捕获流程记录。</summary>
    FlowRecord CaptureRecord(ITaskFlowContext task);
}