using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.GitHub;

/// <summary>GitHub 执行的报告解码器：按执行器身份把 GitHub 执行报告解码为中性数据。</summary>
public sealed class GitHubExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => GitHubExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<GitHubExecutionReportPayload> payload = ExecutionReportRead.ReadPayload(
            snapshot,
            Executor,
            GitHubReportCodec.Read);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        GitHubExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "github",
            report.Phase,
            [
                new ExecutionReportField("operation", new ExecutionReportValue.Text(report.Operation)),
                new ExecutionReportField("repository", new ExecutionReportValue.Text(report.Repository)),
                new ExecutionReportField("statusCode", new ExecutionReportValue.Count(report.StatusCode)),
                new ExecutionReportField("elapsed", new ExecutionReportValue.Elapsed(report.Elapsed)),
            ],
            report.Detail);
    }
}
