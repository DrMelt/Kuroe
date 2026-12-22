using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行的报告解码器：按快照上的执行器身份把 Llm 执行报告与用量解码为中性数据。</summary>
public sealed class LlmExecutionReportDecoder : IExecutionReportDecoder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => LlmExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<LlmExecutionReportPayload> payload = ExecutionReportRead.Read(
            snapshot.Report,
            Executor,
            LlmExecutionReportJson.Default.LlmExecutionReportPayload,
            LlmExecutionReports.Format);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        LlmExecutionReportPayload report = payload.Value;
        ExecutionUsage usage = snapshot.Usage;
        TokenUsage tokens = usage.Tokens;

        return new ExecutionReportData(
            Executor,
            "llm",
            report.Phase,
            [
                new ExecutionReportField("model", new ExecutionReportValue.Text(report.Model)),
                new ExecutionReportField("tools", new ExecutionReportValue.Count(report.Tools)),
                new ExecutionReportField("hasSystemPrompt", new ExecutionReportValue.Flag(report.HasSystemPrompt)),
                new ExecutionReportField(
                    "requests",
                    new ExecutionReportValue.Requests(usage.RequestCount, usage.RequestsWithoutUsage)),
                new ExecutionReportField(
                    "tokens",
                    new ExecutionReportValue.Tokens(
                        tokens.Input,
                        tokens.Output,
                        tokens.Total,
                        tokens.CachedInput,
                        tokens.Reasoning)),
                new ExecutionReportField(
                    "context",
                    new ExecutionReportValue.Context(usage.ContextTokens)),
                new ExecutionReportField("resumable", new ExecutionReportValue.Flag(report.Resumable)),
            ],
            report.Detail);
    }
}
