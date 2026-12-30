using ErrorOr;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>测试用请求入口：记录写入落到内存列表，供会话与工具测试断言。</summary>
internal sealed class TestRecordEntry(ExecutionRequest request) : IExecutionRequestEntry
{
    private const int SegmentLimit = 4096;
    private readonly List<ProcessRecordEntry> _entries = [];

    /// <summary>建立一个空请求的测试入口。</summary>
    public static TestRecordEntry Create() =>
        new(new ExecutionRequest(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("测试"),
            new ExecutorIdentity("test"),
            [],
            [],
            []));

    public IReadOnlyList<ProcessRecordEntry> Entries => _entries;

    public event ProcessRecordHandler? EntryAppended;

    public event ProgressTextHandler? ProgressReported;

    public ExecutionId Id => new(1);

    public ExecutionRequest Request => request;

    private readonly ExecutionStatus _status = new(
        new ExecutionStepId("测试"),
        ExecutionState.Running,
        [],
        null);

    public ExecutionStatus ReadStatus() => _status;

    public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
        throw new NotSupportedException();

    public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
        throw new NotSupportedException();

    public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
        throw new NotSupportedException();

    public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        AppendEntry(ProcessRecordFormats.Plain, label, text, string.Empty, level);

    public void AppendEntry(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information)
    {
        ProcessRecordEntry entry = new(DateTimeOffset.UnixEpoch, level, format, label, text, payload);
        _entries.Add(entry);
        EntryAppended?.Invoke(entry);
    }

    public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        AppendRecord(ProcessRecordFormats.Plain, label, text, string.Empty, level);

    public void AppendRecord(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        _entries.Add(new ProcessRecordEntry(DateTimeOffset.UnixEpoch, level, format, label, text, payload));

    public void AppendContent(string format, string label, string delta)
    {
        if (delta.Length == 0)
        {
            return;
        }

        if (_entries.Count > 0
            && _entries[^1].Format == format
            && _entries[^1].Label == label
            && _entries[^1].Text.Length + delta.Length <= SegmentLimit)
        {
            _entries[^1] = _entries[^1] with { Text = _entries[^1].Text + delta };
            return;
        }

        _entries.Add(new ProcessRecordEntry(
            DateTimeOffset.UnixEpoch,
            ProcessRecordLevel.Information,
            format,
            label,
            delta));
    }

    public void ReportProgress(string text)
    {
        ProgressReported?.Invoke(text);
    }
}
