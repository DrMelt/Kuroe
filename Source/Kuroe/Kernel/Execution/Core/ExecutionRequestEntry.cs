using ErrorOr;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Kernel.Execution;

/// <summary>一次执行的请求入口：把运行器与工具的请求交给执行实例处理。</summary>
internal sealed class ExecutionRequestEntry(ExecutionInstance execution) : IExecutionRequestEntry
{
    /// <inheritdoc/>
    public ExecutionId Id => execution.Id;

    /// <inheritdoc/>
    public ExecutionRequest Request => execution.Request;

    /// <inheritdoc/>
    public ExecutionStatus ReadStatus() => execution.ReadStatus();

    /// <inheritdoc/>
    public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
        execution.SubmitOutputs(values);

    /// <inheritdoc/>
    public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
        execution.ReportCannotComplete(reason);

    /// <inheritdoc/>
    public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
        execution.WithdrawCannotComplete();

    /// <inheritdoc/>
    public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        execution.AppendEntry(ProcessRecordFormats.Plain, label, text, string.Empty, level);

    /// <inheritdoc/>
    public void AppendEntry(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        execution.AppendEntry(format, label, text, payload, level);

    /// <inheritdoc/>
    public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        execution.AppendRecord(ProcessRecordFormats.Plain, label, text, string.Empty, level);

    /// <inheritdoc/>
    public void AppendRecord(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level = ProcessRecordLevel.Information) =>
        execution.AppendRecord(format, label, text, payload, level);

    /// <inheritdoc/>
    public void AppendContent(string format, string label, string delta) =>
        execution.AppendContent(format, label, delta);

    /// <inheritdoc/>
    public void ReportProgress(string text) =>
        execution.ReportProgress(text);
}