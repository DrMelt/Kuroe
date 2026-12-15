using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>任务列表的状态查询工具。只读，不产生状态改动。</summary>
public sealed class TaskListKuroeInfoTool(ITaskReader registry)
{
    /// <summary>列出全部任务的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/ListTasks"),
        $"列出最近 {KuroeInfoOutputLimit.Tasks} 个用户任务：编号、标题、状态、节点进度与执行数。超过上限时给出任务总数与截断标记。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.TasksData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } = ToolFunction.Bind(Definition, () => List(registry));

    /// <summary>任务列表。</summary>
    private static ErrorOr<ToolPayload> List(ITaskReader registry)
    {
        IReadOnlyList<TaskSnapshot> tasks = registry.Snapshots();

        TasksData data = new(
            [
                .. tasks
                    .TakeLast(KuroeInfoOutputLimit.Tasks)
                    .Select(task => new TaskListItemData(
                        task.Id.DisplayKey,
                        task.Title,
                        task.State,
                        task.ProgressSteps,
                        task.TotalSteps,
                        task.LiveExecutions,
                        task.Executions.Count,
                        InfoLabels.Clock(task.LastActivityAt))),
            ],
            tasks.Count,
            tasks.Count > KuroeInfoOutputLimit.Tasks);

        return ToolDataJson.Payload(data, KuroeInfoToolJson.Default.TasksData);
    }
}