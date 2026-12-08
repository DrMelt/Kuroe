using Kuroe.Kernel.Execution.Shared.Contract;

namespace Kuroe.Kernel.Execution.Shared.Output;

/// <summary>一次执行的输出状态：本次已产出的端口值与本轮的无法完成上报。
/// 记录与恢复共用同一形状，求值只经统一已产出视图判定。</summary>
/// <param name="Outputs">本次执行已产出的端口值，分契约段与执行器段。</param>
/// <param name="CannotComplete">本轮上报的无法完成原因，未上报时为空。</param>
public sealed record ExecutionOutputState(
    ExecutionOutputCache Outputs,
    CannotCompleteReport? CannotComplete = null)
{
    /// <summary>没有产出也没有上报的输出状态。</summary>
    public static ExecutionOutputState Empty { get; } = new(ExecutionOutputCache.Empty);
}