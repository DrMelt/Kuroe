using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;



namespace Kuroe.Kernel.Execution.Records.Shared;

/// <summary>把中性执行快照捕获为存档记录。</summary>
public static class ExecutionRecordCapture
{
    /// <summary>捕获一次执行的执行器身份、状态、输入、用量、恢复数据、契约、最终产出与执行器报告。
    /// 报告的执行器身份必须与请求的执行器身份一致。</summary>
    public static ExecutionRecord CaptureRecord(this ExecutionSnapshot snapshot)
    {
        if (snapshot.Report.Executor != snapshot.Request.Executor)
        {
            throw new InvalidOperationException(
                $"报告的执行器 {snapshot.Report.Executor} 与请求的执行器 {snapshot.Request.Executor} 不一致。");
        }

        return new(
            snapshot.Id,
            snapshot.Request.Step,
            snapshot.Request.Executor,
            snapshot.State,
            snapshot.Progress,
            snapshot.CreatedAt,
            snapshot.StartedAt,
            snapshot.FinishedAt,
            snapshot.Failures,
            new ExecutionUsageRecord(
                snapshot.Usage.RequestCount,
                snapshot.Usage.RequestsWithoutUsage,
                new TokenUsageRecord(
                    snapshot.Usage.Tokens.Input,
                    snapshot.Usage.Tokens.Output,
                    snapshot.Usage.Tokens.Total,
                    snapshot.Usage.Tokens.CachedInput,
                    snapshot.Usage.Tokens.Reasoning),
                snapshot.Usage.ContextTokens),
            [.. snapshot.Request.Inputs.Select(input => new ExecutionInputRecord(
                input.Port,
                input.SourceKey is { Length: > 0 } key ? key : input.Source ?? string.Empty,
                input.Text))],
            snapshot.RestoreData is { } restore
                ? new ExecutionRestoreRecord(restore.Format, restore.Payload)
                : null,
            snapshot.Contract is { Outputs: null, CannotComplete: null }
                ? null
                : new ExecutionContractRecord(
                    snapshot.Contract.Outputs,
                    snapshot.Contract.CannotComplete),
            snapshot.Output is { Kind: ExecutionOutputKind.Ports } output
                ? new ExecutionOutputRecord(output.Values)
                : null,
            snapshot.Report,
            snapshot.ContinuedFrom);
    }
}