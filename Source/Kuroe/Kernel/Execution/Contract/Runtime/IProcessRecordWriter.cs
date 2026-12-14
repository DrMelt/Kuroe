using Kuroe.Kernel.Execution.Contract.Records;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>一次执行的记录写入口。条目写入任务记录，读取从任务记录过滤当前执行，不持有独立展示来源。
/// 格式与载荷由调用方给出，本层只转交，不解释。</summary>
public interface IProcessRecordWriter
{
    /// <summary>执行进度变化后给出进度文本。</summary>
    event ProgressTextHandler? ProgressReported;

    /// <summary>追加一条记录，并作为过程条目即时呈现。</summary>
    void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information);

    /// <summary>按记录格式追加一条记录，并作为过程条目即时呈现。</summary>
    void AppendEntry(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        AppendEntry(label, text, level);

    /// <summary>追加一条记录，只进入任务记录，不进入即时记录变化流。</summary>
    void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information);

    /// <summary>按记录格式追加一条记录，只进入任务记录，不进入即时记录变化流。</summary>
    void AppendRecord(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        AppendRecord(label, text, level);

    /// <summary>按记录格式追加一段连续文本，与同执行末尾同格式同标签条目合并。</summary>
    void AppendContent(string format, string label, string delta) =>
        AppendEntry(format, label, delta, string.Empty);

    /// <summary>报告当前活动，文本未变化时不播发。</summary>
    void ReportProgress(string text);
}
