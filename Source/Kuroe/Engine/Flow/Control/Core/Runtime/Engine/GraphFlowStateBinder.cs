using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Flow.Control.Runtime.Engine;

/// <summary>图流程的状态绑定：建立图运行期，恢复节点与端口，处理中断执行并刷新恢复计划。</summary>
public sealed class GraphFlowStateBinder : IFlowStateBinder
{
    /// <inheritdoc/>
    public void Bind(ITaskFlowContext task)
    {
        if (task.FlowState is not GraphFlowState state)
        {
            throw new InvalidOperationException("图流程状态绑定收到非图流程状态。");
        }

        state.Attach(task);
        TaskRuntime runtime = state.Runtime;

        if (state.RestoreNodes.Count > 0 || state.RestorePorts.Count > 0)
        {
            runtime.Restore(state.RestoreNodes, state.RestorePorts);
        }

        if (task.Lifecycle == TaskLifecycle.Terminated)
        {
            runtime.Cancel();
            return;
        }

        foreach (GraphExecution execution in state.Executions
            .Where(execution => execution.State == ExecutionState.Interrupted))
        {
            GraphExecutionSnapshot snapshot = execution.Snapshot();
            RuntimeExecutable node = runtime.Executable(execution.Input.Node);
            InputProgress current = node.Progress;
            InputProgress? instance = runtime.InstanceProgress(node.Path, execution.Input.Instance);
            if (instance is not null && instance != current)
            {
                node.SwitchProgress(instance);
            }

            try
            {
                if (node.Block is null && state.Flow.Graph.ShapeOf(node.Path)?.AwaitsExternalInput == true)
                {
                    node.RequestResume();
                    continue;
                }

                if (snapshot.StartedAt is null)
                {
                    if (node.Block?.Execution == execution.Id)
                    {
                        node.ClearBlock();
                    }

                    node.RequestResume();
                    continue;
                }

                if (node.Block is null)
                {
                    node.EnterBlocked(
                        new NodeBlock("进程退出前未收口。", execution.Id, state.SavedAt));
                }
            }
            finally
            {
                node.SwitchProgress(current);
            }
        }

        runtime.RefreshRestorePlans();
        foreach (GraphExecution execution in state.Executions.Where(execution =>
            execution.State == ExecutionState.Interrupted && execution.Snapshot().StartedAt is not null))
        {
            RuntimeExecutable node = runtime.Executable(execution.Input.Node);
            if (node.Block?.Execution == execution.Id && !runtime.CanRestore(node.Path))
            {
                node.ClearBlock();
                node.RequestResume();
            }
        }
    }
}