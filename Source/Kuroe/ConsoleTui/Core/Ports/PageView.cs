using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.ConsoleTui.Ports;

/// <summary>页面此刻可用的一条命令：标识与菜单文案。容器只按标识分派，不解释含义，文案取自同一文案表。</summary>
/// <param name="Kind">命令标识。</param>
internal sealed record PageCommand(PageCommandKind Kind)
{
    /// <summary>菜单文案，取自命令文案表。</summary>
    public string Label => CommandLabels.Of(Kind);

    /// <summary>回答待输入节点的命令。</summary>
    public static PageCommand AnswerPending { get; } = new(PageCommandKind.AnswerPending);

    /// <summary>一次批准全部待批准节点的命令。</summary>
    public static PageCommand ApprovePending { get; } = new(PageCommandKind.ApprovePending);
}

/// <summary>页面内容来源给出的一页：正文行、该页此刻可用的命令与该页正在展示的任务快照。
/// 命令按页给出，交付完成后不再可用的命令随重载自然消失。</summary>
/// <param name="Lines">正文行。</param>
/// <param name="Commands">该页此刻可用的命令，按菜单顺序。</param>
/// <param name="Task">该页正在展示的任务快照，没有时为空。</param>
internal sealed record PageView(
    IReadOnlyList<ContentLine> Lines,
    IReadOnlyList<PageCommand> Commands,
    TaskSnapshot? Task)
{
    /// <summary>只有正文行的一页：没有命令，也没有正在展示的任务快照。</summary>
    /// <param name="lines">正文行。</param>
    public static PageView Text(IReadOnlyList<ContentLine> lines) => new(lines, [], null);

    /// <summary>正在展示一个任务的一页：命令按该任务的待处理项给出。</summary>
    /// <param name="lines">正文行。</param>
    /// <param name="task">正在展示的任务快照。</param>
    public static PageView OfTask(IReadOnlyList<ContentLine> lines, TaskSnapshot task) =>
        new(lines, CommandsFor(task), task);

    /// <summary>按任务的待处理项给出命令：有待输入节点给回答，有待批准节点给批准。</summary>
    /// <param name="task">任务快照。</param>
    private static PageCommand[] CommandsFor(TaskSnapshot task)
    {
        List<PageCommand> commands = [];
        if (task.Pending.Any(step => step.Kind == PendingStepKind.Input))
        {
            commands.Add(PageCommand.AnswerPending);
        }

        if (task.Pending.Any(step => step.Kind == PendingStepKind.Approve))
        {
            commands.Add(PageCommand.ApprovePending);
        }

        return [.. commands];
    }
}