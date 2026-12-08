using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Restore;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Kernel.Execution.Shared.State;

/// <summary>一次执行的只读形状：请求、状态、过程记录、用量、恢复数据、输出状态与执行器报告。
/// 契约与最终产出都不单独携带，按输出状态与执行请求的输出端口派生。</summary>
public sealed record ExecutionSnapshot(
    ExecutionId Id,
    ExecutionRequest Request,
    ExecutionState State,
    string Progress,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<string> Failures,
    IReadOnlyList<JournalEntry> Journal,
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
