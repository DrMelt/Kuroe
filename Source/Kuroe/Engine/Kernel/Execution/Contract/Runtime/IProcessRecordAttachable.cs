namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>接受记录写入口的执行。写入口由任务域按执行号建立，执行只转发写入与通知。</summary>
public interface IProcessRecordAttachable
{
    /// <summary>附加本次执行的记录写入口。</summary>
    void AttachRecordWriter(IProcessRecordWriter writer);
}