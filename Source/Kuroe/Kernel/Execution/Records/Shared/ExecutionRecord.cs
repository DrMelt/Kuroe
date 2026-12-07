using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.State;



namespace Kuroe.Kernel.Execution.Records.Shared;

/// <summary>一次执行的持久状态。执行记录只使用中性执行端口与不透明来源标识。</summary>
public sealed record ExecutionRecord(
    ExecutionId Id,
    ExecutionStepId Step,
    ExecutorIdentity Executor,
    ExecutionState State,
    string Progress,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<string> Failures,
    ExecutionUsageRecord Usage,
    IReadOnlyList<ExecutionInputRecord> Inputs,
    ExecutionRestoreRecord? RestoreData,
    ExecutionContractRecord? Contract,
    ExecutionOutputRecord? Output,
    ExecutionReport Report,
    ExecutionId? ContinuedFrom);

/// <summary>一次执行的最终产出。</summary>
public sealed record ExecutionOutputRecord(IReadOnlyList<ExecutionOutputValue>? Values);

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

/// <summary>一次执行的本轮契约状态。</summary>
public sealed record ExecutionContractRecord(
    IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>? Outputs = null,
    CannotCompleteReport? CannotComplete = null);