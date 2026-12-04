using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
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

    /// <summary>提交任务的命令。</summary>
    public static PageCommand SubmitTask { get; } = new(PageCommandKind.SubmitTask);

    /// <summary>清理已完成与已终止任务的命令。</summary>
    public static PageCommand ClearSettled { get; } = new(PageCommandKind.ClearSettled);

    /// <summary>改任务标题的命令。</summary>
    public static PageCommand RenameTask { get; } = new(PageCommandKind.RenameTask);

    /// <summary>暂停任务的命令。</summary>
    public static PageCommand PauseTask { get; } = new(PageCommandKind.PauseTask);

    /// <summary>恢复任务的命令。</summary>
    public static PageCommand ResumeTask { get; } = new(PageCommandKind.ResumeTask);

    /// <summary>重新执行被阻塞节点的命令。</summary>
    public static PageCommand RerunBlocked { get; } = new(PageCommandKind.RerunBlocked);

    /// <summary>终止整个任务的命令。</summary>
    public static PageCommand StopTask { get; } = new(PageCommandKind.StopTask);

    /// <summary>停止单个执行的命令。</summary>
    public static PageCommand StopExecution { get; } = new(PageCommandKind.StopExecution);
}

/// <summary>页面内容来源给出的一页：正文行，另可带该页此刻可用的命令、正在展示的任务与执行快照、
/// 内容给出的动态下级页与本页页名。命令按页给出，交付完成后不再可用的命令随重载自然消失。</summary>
/// <param name="Lines">正文行。</param>
internal sealed record PageView(IReadOnlyList<ContentLine> Lines)
{
    /// <summary>该页此刻可用的命令，按菜单顺序。</summary>
    public IReadOnlyList<PageCommand> Commands { get; init; } = [];

    /// <summary>该页正在展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task { get; init; }

    /// <summary>该页正在展示的执行快照，没有时为空。</summary>
    public ExecutionSnapshot? Execution { get; init; }

    /// <summary>内容给出的动态下级页，按声明顺序。</summary>
    public IReadOnlyList<PageDescriptor> Children { get; init; } = [];

    /// <summary>内容给出的本页页名，为空时沿用页面描述的名字。</summary>
    public string? Name { get; init; }

    /// <summary>只有正文行的一页：没有命令，也没有正在展示的快照与下级页。</summary>
    /// <param name="lines">正文行。</param>
    public static PageView Text(IReadOnlyList<ContentLine> lines) => new(lines);

    /// <summary>正在展示一个任务的一页：推进类命令按该任务的状态与待处理项给出，改标题一律给出。</summary>
    /// <param name="lines">正文行。</param>
    /// <param name="task">正在展示的任务快照。</param>
    public static PageView OfTask(IReadOnlyList<ContentLine> lines, TaskSnapshot task) =>
        new(lines) { Commands = TaskCommands.Of(task), Task = task };

    /// <summary>正在展示一次执行的一页：命令按该执行是否可停止给出。</summary>
    /// <param name="lines">正文行。</param>
    /// <param name="task">该执行所属的任务快照。</param>
    /// <param name="execution">正在展示的执行快照。</param>
    public static PageView OfExecution(
        IReadOnlyList<ContentLine> lines,
        TaskSnapshot task,
        ExecutionSnapshot execution) =>
        new(lines)
        {
            Commands = TaskCommands.OfExecution(execution),
            Task = task,
            Execution = execution,
        };
}