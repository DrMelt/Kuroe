using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Forgejo;

/// <summary>Forgejo 执行的报告解码器：按执行器身份把 Forgejo 执行报告解码为中性数据。</summary>
public sealed class ForgejoExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => ForgejoExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<ForgejoExecutionReportPayload> payload = ExecutionReportRead.ReadPayload(
            snapshot,
            Executor,
            ForgejoReportCodec.Read);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        ForgejoExecutionReportPayload report = payload.Value;

        return new ExecutionReportData(
            Executor,
            "forgejo",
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
