using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Gitea;

/// <summary>Gitea 执行的报告解码器：按执行器身份把 Gitea 执行报告解码为中性数据。</summary>
public sealed class GiteaExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => GiteaExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<GiteaExecutionReportPayload> payload = ExecutionReportRead.ReadPayload(
            snapshot,
            Executor,
            GiteaReportCodec.Read);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        GiteaExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "gitea",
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
