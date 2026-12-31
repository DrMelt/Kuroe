using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.GitLab;

/// <summary>GitLab 执行的报告解码器：按执行器身份把 GitLab 执行报告解码为中性数据。</summary>
public sealed class GitLabExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => GitLabExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<GitLabExecutionReportPayload> payload = ExecutionReportRead.ReadPayload(
            snapshot,
            Executor,
            GitLabReportCodec.Read);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        GitLabExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "gitlab",
            report.Phase,
            [
                new ExecutionReportField("operation", new ExecutionReportValue.Text(report.Operation)),
                new ExecutionReportField("project", new ExecutionReportValue.Text(report.Project)),
                new ExecutionReportField("statusCode", new ExecutionReportValue.Count(report.StatusCode)),
                new ExecutionReportField("elapsed", new ExecutionReportValue.Elapsed(report.Elapsed)),
            ],
            report.Detail);
    }
}
