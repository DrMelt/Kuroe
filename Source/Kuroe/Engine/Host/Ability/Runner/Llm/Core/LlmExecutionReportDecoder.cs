using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行的报告解码器：按快照上的执行器身份把 Llm 执行报告与用量载荷解码为中性数据。</summary>
public sealed class LlmExecutionReportDecoder : IExecutionReportDecoder
{
    private const string SummaryKind = "llm";

    /// <inheritdoc/>
    public ExecutorIdentity Executor => LlmExecutionReports.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        ErrorOr<LlmExecutionReportPayload> payload = ExecutionReportRead.ReadPayload(
            snapshot,
            Executor,
            LlmExecutionReportCodec.Read);
        if (payload.IsError)
        {
            return payload.ErrorsOrEmptyList;
        }

        ExecutionUsage usage;
        try
        {
            usage = LlmExecutionDataCodec.Read(snapshot.Data);
        }
        catch (FormatException exception)
        {
            return Error.Failure(
                ExecutionReportErrorCodes.Data,
                $"执行器 {Executor} 的执行数据无法读取：{exception.Message}");
        }

        LlmExecutionReportPayload report = payload.Value;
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

    /// <inheritdoc/>
    public ErrorOr<ExecutionReportData?> Summary(ExecutionSnapshot snapshot)
    {
        ExecutionUsage usage;
        try
        {
            usage = LlmExecutionDataCodec.Read(snapshot.Data);
        }
        catch (FormatException exception)
        {
            return Error.Failure(
                ExecutionReportErrorCodes.Data,
                $"执行器 {Executor} 的执行数据无法读取：{exception.Message}");
        }

        if (usage.RequestCount == 0)
        {
            return (ExecutionReportData?)null;
        }

        TokenUsage tokens = usage.Tokens;
        return new ExecutionReportData(
            Executor,
            SummaryKind,
            ExecutionReportPhase.Succeeded,
            [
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
            ],
            Detail: null);
    }
}
