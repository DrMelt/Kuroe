using Kuroe.Kernel.Execution.Contract.Records;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Flow.TestSupport;

/// <summary>测试用记录入口：接受写入但不保留条目，用于只需要执行能启动的用例。</summary>
public sealed class NullRecordWriter : IProcessRecordWriter
{
    /// <inheritdoc/>
    public event ProgressTextHandler? ProgressReported
    {
        add { }
        remove { }
    }

    /// <inheritdoc/>
    public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
    {
    }

    /// <inheritdoc/>
    public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
    {
    }

    /// <inheritdoc/>
    public void AppendContent(string format, string label, string delta)
    {
    }

    /// <inheritdoc/>
    public void ReportProgress(string text)
    {
    }
}
