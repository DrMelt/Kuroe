using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.State;



namespace Kuroe.Kernel.Execution.Records.Shared;

/// <summary>把中性执行快照捕获为存档记录。</summary>
public static class ExecutionRecordCapture
{
    /// <summary>捕获一次执行的状态、输入、用量、恢复数据与输出状态。最终产出由输出状态派生，不单独落存档。</summary>
    public static ExecutionRecord CaptureRecord(this ExecutionSnapshot snapshot) =>
        new(
            snapshot.Id,
            snapshot.Request.Step,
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
            snapshot.ContinuedFrom,
            CaptureOutputs(snapshot.Outputs));

    /// <summary>输出状态全空时不落存档字段。</summary>
    private static ExecutionOutputStateRecord? CaptureOutputs(ExecutionOutputState outputs) =>
        outputs.Outputs.ContractOutputs.Count == 0
            && outputs.Outputs.ExecutorOutputs.Count == 0
            && outputs.CannotComplete is null
            ? null
            : ExecutionOutputStateRecord.Capture(outputs);
}