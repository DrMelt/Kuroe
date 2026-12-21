using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件写入执行的表现提供者：按快照上的执行器身份把文件写入报告解码为表现段。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空表现。</summary>
public sealed class FileWriteExecutionPresentationProvider : IExecutionPresentationProvider
{
    private const string Title = "文件写入";

    /// <inheritdoc/>
    public ExecutorIdentity Executor => FileExecutionReports.WriteExecutor;

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot)
    {
        ErrorOr<FileExecutionReportPayload> payload = ExecutionReportPayload.Read(
            snapshot,
            Executor,
            FileExecutionReportJson.Default.FileExecutionReportPayload,
            FileExecutionReports.WriteFormat);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        FileExecutionReportPayload report = payload.Value;
        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Field("阶段", ExecutionReportLabels.Phase(report.Phase)),
            new FlowSectionElement.Field("路径", report.Path),
            new FlowSectionElement.Field("字节", ExecutionReportLabels.Count(report.Bytes)),
            new FlowSectionElement.Field("字符", ExecutionReportLabels.Count(report.Chars)),
            new FlowSectionElement.Field("拒绝原因", ExecutionReportLabels.Text(report.Rejection)),
            .. Detail(report.Detail),
        ];

        return new FlowPresentationSection(Title, elements);
    }

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot) =>
        (FlowPresentationSection?)null;

    private static IEnumerable<FlowSectionElement> Detail(string? detail) =>
        ExecutionReportLabels.Detail(detail) is { } element ? [element] : [];
}