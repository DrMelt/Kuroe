using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Execution.Record.Contract;

/// <summary>把中性执行快照捕获为存档记录。</summary>
public static class ExecutionRecordCapture
{
    /// <summary>捕获一次执行的执行器身份、状态、输入、执行数据与输出状态。
    /// 执行数据中的报告执行器身份由所在执行记录的执行器身份给出。</summary>
    public static ExecutionRecord CaptureRecord(this ExecutionSnapshot snapshot)
    {
        return new(
            snapshot.Id,
            snapshot.Request.Step,
            snapshot.Request.Executor,
            snapshot.State,
            snapshot.CreatedAt,
            snapshot.StartedAt,
            snapshot.FinishedAt,
            snapshot.Failures,
            snapshot.Data.Normalize(),
            [.. snapshot.Request.Inputs.Select(input => new ExecutionInputRecord(
                input.Port,
                input.SourceKey is { Length: > 0 } key ? key : input.Source ?? string.Empty,
                input.Text))],
            CaptureOutputs(snapshot.Outputs),
            snapshot.ContinuedFrom);
    }

    /// <summary>输出状态全空时不落存档字段。</summary>
    private static ExecutionOutputStateRecord? CaptureOutputs(ExecutionOutputState outputs) =>
        outputs.Outputs.ContractOutputs.Count == 0
            && outputs.Outputs.ExecutorOutputs.Count == 0
            && outputs.CannotComplete is null
            ? null
            : ExecutionOutputStateRecord.Capture(outputs);
}
