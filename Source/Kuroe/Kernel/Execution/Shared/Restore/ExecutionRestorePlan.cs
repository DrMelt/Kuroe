using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Kernel.Execution.Shared.Restore;

/// <summary>从存档重建一次执行所需的中性数据。契约与最终产出都不携带，按输出状态与执行请求的输出端口派生。</summary>
public sealed record ExecutionRestorePlan(
    ExecutionId Id,
    ExecutionRequest Request,
    DateTimeOffset CreatedAt,
    ExecutionState State,
    string Progress,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<string> Failures,
    ExecutionUsage Usage,
    ExecutionRestoreState? RestoreData,
    ExecutionOutputState Outputs,
    ExecutionReport Report,
    ExecutionId? ContinuedFrom);
