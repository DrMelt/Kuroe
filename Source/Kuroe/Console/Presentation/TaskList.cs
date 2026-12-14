using Kuroe.Console.PortContract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>任务列表的内容构建：一张标准表格，给出任务键末尾 8 位、标题、流程、步骤前沿、状态、
/// 待处理数与最近活动，行由内容来源挂上打开任务概览的动作。没有任务时另给一行提示。</summary>
internal static class TaskList
{
    /// <summary>没有任务时的一行提示。</summary>
    public const string Empty = "还没有任务。";

    /// <summary>任务列表的标准表格：任务键、标题、流程、步骤前沿、状态、待处理与最近活动。</summary>
    /// <param name="tasks">全部任务的快照。</param>
    public static PageTable Table(IReadOnlyList<TaskSnapshot> tasks) =>
        new(
            ["#", "标题", "流程", "进度", "状态", "待处理", "最近"],
            [
                .. tasks.Select(task => new PageTableRow(
                [
                    task.Id.DisplayKey,
                    Truncation.Marked(task.Title, Truncation.TitleLimit),
                    task.View.Name,
                    TaskProgressText.Steps(task),
                    Labels.Of(task.State),
                    $"{task.Pending.Count}",
                    Labels.Clock(task.LastActivityAt),
                ])),
            ]);
}