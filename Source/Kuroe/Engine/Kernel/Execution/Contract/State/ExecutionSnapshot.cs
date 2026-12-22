using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.Kernel.Execution.Contract.State;

/// <summary>一次执行的只读形状：请求、状态、用量、恢复数据、输出状态与执行器报告。
/// 契约与最终产出都不单独携带，按输出状态与执行请求的输出端口派生。过程记录由任务记录承载。</summary>
public sealed record ExecutionSnapshot(
    ExecutionId Id,
    ExecutionRequest Request,
    ExecutionState State,
    string Progress,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<ExecutionFailure> Failures,
    ExecutionUsage Usage,
    ExecutionRestoreState? RestoreData,
    ExecutionOutputState Outputs,
    ExecutionReport Report,
    ExecutionId? ContinuedFrom)
{
    /// <summary>本轮契约状态，由输出状态派生。</summary>
    public ExecutionContract Contract => ExecutionContractRules.Of(Outputs);

    /// <summary>最终产出，由输出状态与执行请求的输出端口按声明序装配；未成功的执行没有最终产出。</summary>
    public ExecutionOutput? Output =>
        State == ExecutionState.Succeeded
            ? ExecutionOutputRules.Assemble(Request, Outputs.Outputs)
            : null;
}
