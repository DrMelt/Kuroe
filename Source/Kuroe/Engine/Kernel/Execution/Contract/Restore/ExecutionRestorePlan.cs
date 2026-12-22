using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.Kernel.Execution.Contract.Restore;

/// <summary>从存档重建一次执行所需的中性数据。契约与最终产出都不携带，按输出状态与执行请求的输出端口派生。</summary>
public sealed record ExecutionRestorePlan(
    ExecutionId Id,
    ExecutionRequest Request,
    DateTimeOffset CreatedAt,
    ExecutionState State,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<ExecutionFailure> Failures,
    ExecutionUsage Usage,
    ExecutionRestoreState? RestoreData,
    ExecutionOutputState Outputs,
    ExecutionReport Report,
    ExecutionId? ContinuedFrom);
