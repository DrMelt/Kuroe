using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Ports;

/// <summary>页面此刻可用的一条命令：标识、可选对象主体与菜单文案。容器只按标识分派，不解释含义，文案取自同一文案表。</summary>
/// <param name="Kind">命令标识。</param>
/// <param name="Subject">命令作用的规范对象标识，没有对象主体的命令为空。</param>
internal sealed record PageCommand(PageCommandKind Kind, string? Subject = null)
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

    /// <summary>向会话发送一条消息的命令。</summary>
    public static PageCommand SendMessage { get; } = new(PageCommandKind.SendMessage);

    /// <summary>切换全局模型的命令。</summary>
    public static PageCommand SwitchModel { get; } = new(PageCommandKind.SwitchModel);

    /// <summary>切换会话模式的命令。</summary>
    public static PageCommand SwitchMode { get; } = new(PageCommandKind.SwitchMode);

    /// <summary>重命名会话的命令。</summary>
    public static PageCommand RenameSession { get; } = new(PageCommandKind.RenameSession);

    /// <summary>删除会话的命令。</summary>
    public static PageCommand DeleteSession { get; } = new(PageCommandKind.DeleteSession);

    /// <summary>新建会话的命令。</summary>
    public static PageCommand NewSession { get; } = new(PageCommandKind.NewSession);

    /// <summary>选择会话的命令。</summary>
    public static PageCommand SelectSession { get; } = new(PageCommandKind.SelectSession);

    /// <summary>导入流程文件的命令。</summary>
    public static PageCommand ImportFlow { get; } = new(PageCommandKind.ImportFlow);

    /// <summary>添加提供商的命令。</summary>
    public static PageCommand AddProvider { get; } = new(PageCommandKind.AddProvider);

    /// <summary>更换提供商凭据的命令。</summary>
    public static PageCommand SetProviderKey { get; } = new(PageCommandKind.SetProviderKey);

    /// <summary>删除提供商的命令。</summary>
    public static PageCommand RemoveProvider { get; } = new(PageCommandKind.RemoveProvider);

    /// <summary>注册模型的命令。</summary>
    public static PageCommand AddModel { get; } = new(PageCommandKind.AddModel);

    /// <summary>选择模型的命令。</summary>
    public static PageCommand SelectModel { get; } = new(PageCommandKind.SelectModel);

    /// <summary>注销模型的命令。</summary>
    public static PageCommand RemoveModel { get; } = new(PageCommandKind.RemoveModel);

    /// <summary>导出目录的命令。</summary>
    public static PageCommand ExportCatalog { get; } = new(PageCommandKind.ExportCatalog);

    /// <summary>导入目录的命令。</summary>
    public static PageCommand ImportCatalog { get; } = new(PageCommandKind.ImportCatalog);

    /// <summary>写入设置项新值的命令。</summary>
    public static PageCommand SetSetting { get; } = new(PageCommandKind.SetSetting);

    /// <summary>删除用户层设置项的命令。</summary>
    public static PageCommand ClearSetting { get; } = new(PageCommandKind.ClearSetting);
}

/// <summary>页面内容来源给出的一页：正文行，另可带该页此刻可用的命令、正在展示的任务与执行快照、
/// 内容给出的动态下级页、本页页名、标准表格或标准树。命令按页给出，交付完成后不再可用的命令随重载自然消失。
/// 正文行可以携带打开下级页或执行命令的动作，列表页因此可以直接从行进入；表格与树页由界面库标准视图承载。</summary>
/// <param name="Rows">正文行。</param>
internal sealed record PageView(IReadOnlyList<PageRow> Rows)
{
    /// <summary>只有文本行的一页，行没有动作。</summary>
    /// <param name="lines">只读内容行。</param>
    public PageView(IReadOnlyList<ContentLine> lines)
        : this([.. lines.Select(PageRow.From)])
    {
    }

    /// <summary>正文的只读文本视图，供尚未迁移的展示路径使用。</summary>
    public IReadOnlyList<ContentLine> Lines => [.. Rows.Select(row => row.ToLine())];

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

    /// <summary>该页的标准表格，没有时为 rows 视图。</summary>
    public PageTable? Table { get; init; }

    /// <summary>该页的标准树，没有时为 rows 视图。</summary>
    public PageTree? Tree { get; init; }

    /// <summary>该页的对话工作区，没有时为 rows 视图。</summary>
    public PageChat? Chat { get; init; }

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