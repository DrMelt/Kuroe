using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>一次执行的只读形状。</summary>
public sealed record GraphExecutionSnapshot(
    ExecutionId Id,
    GraphExecutionInput Input,
    ExecutionState State,
    string Progress,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<ExecutionFailure> Failures,
    ExecutionUsage Usage,
    bool HasRestoreData = false,
    ExecutionId? ContinuedFrom = null)
{
    /// <summary>本次执行的产出，未收口或没有产出时为空。</summary>
    public ExecutionOutput? Output { get; init; }

    /// <summary>到给定时刻为止的已耗时，未结束时按该时刻算。</summary>
    public TimeSpan ElapsedAt(DateTimeOffset now) => (FinishedAt ?? now) - (StartedAt ?? CreatedAt);
}