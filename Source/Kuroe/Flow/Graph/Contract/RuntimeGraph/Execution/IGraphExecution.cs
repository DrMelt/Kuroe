using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;



namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>一次图执行对宿主的视图：所属上下文、状态快照与状态与状态快照。状态改动只在引擎内部。</summary>
public interface IGraphExecution
{
    /// <summary>执行标识。</summary>
    ExecutionId Id { get; }

    /// <summary>本次执行的输入。</summary>
    GraphExecutionInput Input { get; }

    /// <summary>当前执行状态。</summary>
    ExecutionState State { get; }

    /// <summary>当前状态的只读快照。</summary>
    GraphExecutionSnapshot Snapshot();
}