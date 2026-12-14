using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Kernel.TaskModel.Runtime;

/// <summary>一次执行的记录写入口。条目直接写入任务记录并带上执行号，不持有条目副本。</summary>
internal sealed class TaskProcessRecordWriter(WorkTask task, ExecutionId execution) : IProcessRecordWriter
{
    private readonly WorkTask _task = task;
    private readonly ExecutionId _execution = execution;
    private readonly Lock _progressGate = new();
    private string _progress = string.Empty;

    /// <inheritdoc/>
    public event ProgressTextHandler? ProgressReported;

    /// <inheritdoc/>
    public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        AppendEntry(ProcessRecordFormats.Plain, label, text, string.Empty, level);

    /// <inheritdoc/>
    public void AppendEntry(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information)
    {
        ProcessRecordEntry entry = new(
            _task.Time.GetUtcNow(),
            level,
            format,
            label,
            text,
            payload,
            _execution);
        int index = _task.AppendRecordEntry(entry);
        _task.NotifyRecordChanged(new ProcessRecordChange(_task.Id, index, entry, string.Empty, true));
        _task.NotifyChanged();
    }

    /// <inheritdoc/>
    public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        AppendRecord(ProcessRecordFormats.Plain, label, text, string.Empty, level);

    /// <inheritdoc/>
    public void AppendRecord(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information)
    {
        _task.AppendRecordEntry(new ProcessRecordEntry(
            _task.Time.GetUtcNow(),
            level,
            format,
            label,
            text,
            payload,
            _execution));
        _task.NotifyChanged();
    }

    /// <inheritdoc/>
    public void AppendContent(string format, string label, string delta)
    {
        if (delta.Length == 0)
        {
            return;
        }

        ProcessRecordChange change = _task.AppendContentEntry(_execution, format, label, delta);
        _task.NotifyRecordChanged(change);
        if (change.Added)
        {
            _task.NotifyChanged();
        }
        else
        {
            _task.NotifyChangedThrottled();
        }
    }

    /// <inheritdoc/>
    public void ReportProgress(string text)
    {
        lock (_progressGate)
        {
            if (_progress == text)
            {
                return;
            }

            _progress = text;
        }

        ProgressReported?.Invoke(text);
    }
}
