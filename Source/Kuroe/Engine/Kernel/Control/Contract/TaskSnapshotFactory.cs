using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Control.Contract;

/// <summary>任务的公共快照装配：任务身份与状态、执行、过程记录、等待步骤和开始文本。</summary>
public static class TaskSnapshotFactory
{
    /// <summary>按任务当前状态、流程视图与等待步骤装配快照。</summary>
    public static TaskSnapshot Create(
        ITaskFlowView task,
        IFlowView view,
        FlowTexts startTexts) =>
        new(
            task.Id,
            task.Title,
            task.Inputs,
            view,
            task.State,
            task.Executions.Count(execution => execution.IsLive),
            task.RecordEntries,
            task.CreatedAt,
            task.LastActivityAt)
        {
            Executions = [.. task.Executions.Select(execution => execution.Snapshot())],
            Pending = [.. task.Pending.Select(PendingOf)],
            StartTexts = startTexts,
        };

    /// <summary>按任务当前状态与流程视图装配列表概要，不生成执行与过程记录快照。</summary>
    public static TaskSummary Summary(ITaskFlowView task, IFlowView view) =>
        new(
            task.Id,
            task.Title,
            view.Name,
            task.State,
            task.Executions.Count(execution => execution.IsLive),
            ProgressOf(view),
            view.Steps.Count,
            task.Pending.Count,
            task.CreatedAt,
            task.LastActivityAt);

    private static int ProgressOf(IFlowView view)
    {
        int progress = 0;
        for (int index = 0; index < view.Steps.Count; index++)
        {
            if (view.Steps[index].State == FlowItemState.Done)
            {
                progress = index + 1;
            }
        }

        return progress;
    }

    private static PendingStepView PendingOf(FlowPendingStep pending) => new(
        pending.Step.Value,
        pending.Kind == FlowPendingKind.Approve ? PendingStepKind.Approve : PendingStepKind.Input,
        pending.Question);
}