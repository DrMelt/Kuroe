using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>任务动作端口：把任务域既有的控制动作原样交给宿主，八种动作各对应一个方法。
/// 返回错误集合即动作未生效，动作语义与任务域规则都不在这一层。</summary>
internal interface ITaskActionPort
{
    /// <summary>按流程模板与开始输入提交任务，返回已提交任务的快照。</summary>
    /// <param name="flow">选定的流程模板。</param>
    /// <param name="inputs">开始输入。</param>
    ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs);

    /// <summary>暂停任务。</summary>
    /// <param name="task">任务号。</param>
    ErrorOr<Success> Pause(TaskId task);

    /// <summary>恢复暂停的任务。</summary>
    /// <param name="task">任务号。</param>
    ErrorOr<Success> Resume(TaskId task);

    /// <summary>重新执行被阻塞的节点。</summary>
    /// <param name="task">任务号。</param>
    ErrorOr<Success> Rerun(TaskId task);

    /// <summary>终止整个任务。</summary>
    /// <param name="task">任务号。</param>
    ErrorOr<Success> StopTask(TaskId task);

    /// <summary>改任务标题。</summary>
    /// <param name="task">任务号。</param>
    /// <param name="title">新标题。</param>
    ErrorOr<Success> Rename(TaskId task, string title);

    /// <summary>清理已完成与已终止的任务，返回被清掉的任务号。</summary>
    ErrorOr<IReadOnlyList<TaskId>> ClearSettled();

    /// <summary>停止单个执行。</summary>
    /// <param name="execution">执行号。</param>
    ErrorOr<Success> StopExecution(ExecutionId execution);
}