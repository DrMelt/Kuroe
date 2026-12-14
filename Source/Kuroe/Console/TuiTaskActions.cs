using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console;

/// <summary>任务动作端口的实现：八种动作各自委托宿主既有的任务控制服务，提交按流程模板的实现标识提交。
/// 只在会话装配处接线，界面容器只经端口使用。</summary>
/// <param name="tasks">宿主对任务域的动作端口。</param>
internal sealed class TuiTaskActions(ITaskControl tasks) : ITaskActionPort
{
    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs) =>
        flow.Implementation is { } implementation
            ? tasks.Submit(inputs, new FlowName(flow.Name), implementation, null)
            : [Error.Validation(FlowErrorCodes.FlowAssembly, $"流程 {flow.Name} 没有实现标识，不能提交。")];

    /// <inheritdoc/>
    public ErrorOr<Success> Pause(TaskId task) => tasks.Pause(task);

    /// <inheritdoc/>
    public ErrorOr<Success> Resume(TaskId task) => tasks.ResumeTask(task);

    /// <inheritdoc/>
    public ErrorOr<Success> Rerun(TaskId task) => tasks.Rerun(task);

    /// <inheritdoc/>
    public ErrorOr<Success> StopTask(TaskId task) => tasks.StopTask(task);

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId task, string title) => tasks.Rename(task, title);

    /// <inheritdoc/>
    public ErrorOr<IReadOnlyList<TaskId>> ClearSettled() => tasks.ClearSettled();

    /// <inheritdoc/>
    public ErrorOr<Success> StopExecution(ExecutionId execution) => tasks.StopExecution(execution);
}