using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.TaskModel.Runtime.Persistence;

/// <summary>从存档恢复任务并加入任务域。未完成的任务启动推进循环；完成与终止的任务只恢复状态，不再推进。</summary>
public sealed class TaskRestoreRuntime(
    TaskRegistry registry,
    IExecutionRuntime executions,
    IFlowProviderSource providers,
    IFlowRuntime runner,
    TimeProvider time) : ITaskRestoreRuntime
{
    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Restore(TaskRecord record)
    {
        ErrorOr<FlowProvider> resolved = providers.Find(record.Flow.Identity);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        FlowProvider provider = resolved.Value;
        ErrorOr<FlowRestore> restored = provider.Submission.Restore(record);
        if (restored.IsError)
        {
            return restored.ErrorsOrEmptyList;
        }

        WorkTask task = WorkTask.Restore(
            registry,
            executions,
            record,
            provider,
            restored.Value.State,
            restored.Value.StartTexts,
            restored.Value.Executions,
            time);
        registry.Adopt(task);
        lock (task.Gate)
        {
            foreach (IExecution execution in task.Executions)
            {
                registry.RestoreExecution(task, execution);
            }

            if (!record.Completed && record.Lifecycle != TaskLifecycle.Terminated)
            {
                if (registry.PauseOnLoad)
                {
                    task.PauseOnLoad();
                }

                runner.Restore(task, restored.Value.Seed);
            }
        }

        task.NotifyChanged();

        return task.Snapshot();
    }
}