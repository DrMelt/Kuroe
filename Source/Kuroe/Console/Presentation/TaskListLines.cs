using Kuroe.Console.Ports;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>任务列表的内容构建：一行一个任务，给出任务键末尾 8 位、标题、流程、创建时间、状态、
/// 待处理数与最近活动。只给行，渲染由界面决定。</summary>
internal static class TaskListLines
{
    /// <summary>没有任务时的一行提示。</summary>
    public const string Empty = "还没有任务。";

    /// <summary>任务列表的正文行，按快照给出的顺序。</summary>
    /// <param name="tasks">全部任务的快照。</param>
    public static IReadOnlyList<ContentLine> Of(IReadOnlyList<TaskSnapshot> tasks)
    {
        if (tasks.Count == 0)
        {
            return [new ContentLine(Empty, Tone.Hint)];
        }

        return [.. tasks.Select(Line)];
    }

    /// <summary>一个任务的一行。</summary>
    /// <param name="task">任务快照。</param>
    private static ContentLine Line(TaskSnapshot task) =>
        new(
            $"#{task.Id.Short} · {Truncation.Marked(task.Title, Truncation.TitleLimit)}"
            + $" · {task.View.Name} · {Labels.Clock(task.CreatedAt)} · {Labels.Of(task.State)}"
            + $" · 待处理 {task.Pending.Count} · 最近 {Labels.Clock(task.LastActivityAt)}",
            ToneTable.Of(task.State));

    /// <summary>任务列表的标准表格：任务键、标题、流程、创建时间、状态、待处理与最近活动。</summary>
    /// <param name="tasks">全部任务的快照。</param>
    public static PageTable Table(IReadOnlyList<TaskSnapshot> tasks) =>
        new(
            ["#", "标题", "流程", "创建", "状态", "待处理", "最近"],
            [
                .. tasks.Select(task => new PageTableRow(
                [
                    task.Id.Short,
                    Truncation.Marked(task.Title, Truncation.TitleLimit),
                    task.View.Name,
                    Labels.Clock(task.CreatedAt),
                    Labels.Of(task.State),
                    $"{task.Pending.Count}",
                    Labels.Clock(task.LastActivityAt),
                ])),
            ]);
}