using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Control.Contract;

/// <summary>从存档恢复的流程状态。</summary>
public sealed record FlowRestore(
    IFlowState State,
    FlowTexts StartTexts,
    IReadOnlyList<IExecution> Executions,
    FlowSeed Seed);