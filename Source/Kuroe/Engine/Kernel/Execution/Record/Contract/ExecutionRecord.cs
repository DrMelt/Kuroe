using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;



namespace Kuroe.Kernel.Execution.Record.Contract;

/// <summary>一次执行的持久状态。执行记录只使用中性执行端口与不透明来源标识。
/// 输出状态没有产出也没有上报时为空。</summary>
public sealed record ExecutionRecord(
    ExecutionId Id,
    ExecutionStepId Step,
    ExecutorIdentity Executor,
    ExecutionState State,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<ExecutionFailure> Failures,
    ExecutionUsageRecord Usage,
    IReadOnlyList<ExecutionInputRecord> Inputs,
    ExecutionRestoreRecord? RestoreData,
    ExecutionOutputStateRecord? Outputs,
    ExecutionReport Report,
    ExecutionId? ContinuedFrom);

/// <summary>一次执行进入某个输入端口的取值与不透明来源标识。</summary>
public sealed record ExecutionInputRecord(
    ExecutionPortName Port,
    string Source,
    string Text);

/// <summary>一次执行保留的恢复负载，格式由执行实现解释。</summary>
public sealed record ExecutionRestoreRecord(
    string Format,
    string Payload);

/// <summary>一次执行的模型请求用量。</summary>
public sealed record ExecutionUsageRecord(
    int RequestCount,
    int RequestsWithoutUsage,
    TokenUsageRecord Tokens,
    long? ContextTokens);

/// <summary>一次执行累计的模型 token 用量。</summary>
public sealed record TokenUsageRecord(
    long? Input,
    long? Output,
    long? Total,
    long? CachedInput,
    long? Reasoning);

/// <summary>一次执行的输出状态：契约段与执行器段各自一张端口表，以及本轮的无法完成上报。
/// 最终产出不落存档，恢复后按输出状态与执行请求的输出端口重新装配。</summary>
public sealed record ExecutionOutputStateRecord(
    IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>? ContractOutputs = null,
    IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>? ExecutorOutputs = null,
    CannotCompleteReport? CannotComplete = null)
{
    /// <summary>还原为中性输出状态：两段端口表各自还原，无法完成上报原样带出。</summary>
    public ExecutionOutputState Neutral() =>
        new(
            ExecutionOutputCache.Empty
                .WriteTo(ExecutionOutputOrigin.Contract, [.. ContractOutputs?.Values ?? []])
                .WriteTo(ExecutionOutputOrigin.Executor, [.. ExecutorOutputs?.Values ?? []]),
            CannotComplete);

    /// <summary>由中性输出状态捕获记录，两段端口表为空时留空。</summary>
    public static ExecutionOutputStateRecord Capture(ExecutionOutputState outputs) =>
        new(
            Section(outputs.Outputs.ContractOutputs),
            Section(outputs.Outputs.ExecutorOutputs),
            outputs.CannotComplete);

    private static IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>? Section(
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> values) =>
        values.Count == 0 ? null : values;
}
