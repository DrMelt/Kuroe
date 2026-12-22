using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件写入执行的报告解码器：按快照上的执行器身份把文件写入报告解码为中性数据。</summary>
public sealed class FileWriteExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => FileExecutionReports.WriteExecutor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<FileExecutionReportPayload> payload = ExecutionReportRead.Read(
            snapshot.Report,
            Executor,
            FileExecutionReportJson.Default.FileExecutionReportPayload,
            FileExecutionReports.WriteFormat);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        FileExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "file.write",
            report.Phase,
            [
                new ExecutionReportField("path", new ExecutionReportValue.Text(report.Path)),
                new ExecutionReportField("bytes", new ExecutionReportValue.Count(report.Bytes)),
                new ExecutionReportField("chars", new ExecutionReportValue.Count(report.Chars)),
                new ExecutionReportField("rejection", new ExecutionReportValue.Text(report.Rejection)),
            ],
            report.Detail);
    }
}
