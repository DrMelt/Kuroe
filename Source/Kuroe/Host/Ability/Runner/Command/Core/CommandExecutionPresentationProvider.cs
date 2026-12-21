using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Runner.Command;

/// <summary>命令执行的表现提供者：按快照上的执行器身份把命令执行报告解码为表现段。
/// 报告未记录、格式不受支持与负载不可读都返回错误，不退回空表现。</summary>
public sealed class CommandExecutionPresentationProvider : IExecutionPresentationProvider
{
    private const string Title = "命令执行";

    /// <inheritdoc/>
    public ExecutorIdentity Executor => CommandExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot)
    {
        ErrorOr<CommandExecutionReportPayload> payload = ExecutionReportPayload.Read(
            snapshot,
            Executor,
            CommandExecutionReportJson.Default.CommandExecutionReportPayload,
            CommandExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        CommandExecutionReportPayload report = payload.Value;
        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Field("阶段", ExecutionReportLabels.Phase(report.Phase)),
            new FlowSectionElement.Field("程序", report.Program),
            new FlowSectionElement.Field("参数", report.Arguments.Count == 0
                ? "—"
                : string.Join(' ', report.Arguments)),
            new FlowSectionElement.Field("工作目录", ExecutionReportLabels.Text(report.WorkingDirectory)),
            new FlowSectionElement.Field("等待上限", $"{ExecutionReportLabels.Count(report.TimeoutSeconds)} 秒"),
            new FlowSectionElement.Field("超时", ExecutionReportLabels.Flag(report.TimedOut)),
            new FlowSectionElement.Field("退出码", ExecutionReportLabels.Count(report.ExitCode)),
            new FlowSectionElement.Field("耗时", ExecutionReportLabels.Elapsed(report.Elapsed)),
            new FlowSectionElement.Field("输出字符", ExecutionReportLabels.Count(report.OutputChars)),
            new FlowSectionElement.Field("已截断", ExecutionReportLabels.Flag(report.Truncated)),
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