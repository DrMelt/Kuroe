using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract.State;

/// <summary>一次执行的只读形状：请求、状态、执行数据、输出状态与过程。执行数据包含执行器自定义数据、恢复数据与报告。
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
    ExecutionData Data,
    ExecutionOutputState Outputs,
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
