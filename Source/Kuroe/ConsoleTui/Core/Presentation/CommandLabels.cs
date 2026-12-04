using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页面上一条可用命令的标识。容器只按标识分派，不解释命令含义。</summary>
internal enum PageCommandKind
{
    /// <summary>回答任务里等待输入的节点。</summary>
    AnswerPending,

    /// <summary>一次批准任务里全部等待批准的节点。</summary>
    ApprovePending,

    /// <summary>提交任务。</summary>
    SubmitTask,

    /// <summary>清理已完成与已终止的任务。</summary>
    ClearSettled,

    /// <summary>改任务标题。</summary>
    RenameTask,

    /// <summary>暂停任务。</summary>
    PauseTask,

    /// <summary>恢复暂停的任务。</summary>
    ResumeTask,

    /// <summary>重新执行被阻塞的节点。</summary>
    RerunBlocked,

    /// <summary>终止整个任务。</summary>
    StopTask,

    /// <summary>停止单个执行。</summary>
    StopExecution,
}

/// <summary>页命令文案的唯一来源：命令标识对应的菜单文案、点名标题与点名项、回答输入标题、确认标题与交付结果都只在这里出现。</summary>
internal static class CommandLabels
{
    /// <summary>回答待输入节点的菜单文案。</summary>
    public const string Answer = "回答等待输入的节点";

    /// <summary>一次批准全部待批准节点的菜单文案。</summary>
    public const string Approve = "批准全部待批准节点";

    /// <summary>提交任务的菜单文案。</summary>
    public const string Submit = "提交任务";

    /// <summary>清理已完成与已终止任务的菜单文案。</summary>
    public const string Clear = "清理已完成与已终止的任务";

    /// <summary>改任务标题的菜单文案。</summary>
    public const string Rename = "改任务标题";

    /// <summary>暂停任务的菜单文案。</summary>
    public const string Pause = "暂停任务";

    /// <summary>恢复任务的菜单文案。</summary>
    public const string Resume = "恢复任务";

    /// <summary>重新执行被阻塞节点的菜单文案。</summary>
    public const string Rerun = "重新执行被阻塞的节点";

    /// <summary>终止整个任务的菜单文案。</summary>
    public const string StopTask = "终止整个任务";

    /// <summary>停止单个执行的菜单文案。</summary>
    public const string StopExecution = "停止该执行";

    /// <summary>多个待输入节点时的点名标题。</summary>
    public const string Pick = "选择要回答的节点";

    /// <summary>回答输入的标题。</summary>
    public const string AnswerTitle = "回答等待输入的内容";

    /// <summary>选择流程的标题。</summary>
    public const string PickFlow = "选择流程";

    /// <summary>开始输入的标题。</summary>
    public const string StartInputTitle = "开始输入";

    /// <summary>改任务标题的输入标题。</summary>
    public const string RenameTitle = "输入新的任务标题";

    /// <summary>提交前再确认的标题。</summary>
    public const string ConfirmSubmit = "提交这个任务？";

    /// <summary>提交确认项。</summary>
    public const string ConfirmSubmitYes = "提交任务";

    /// <summary>提交保留现状项。</summary>
    public const string ConfirmSubmitNo = "取消提交";

    /// <summary>终止任务前再确认的标题。</summary>
    public const string ConfirmStopTask = "终止这个任务？";

    /// <summary>终止任务确认项。</summary>
    public const string ConfirmStopTaskYes = "确认终止整个任务";

    /// <summary>终止任务保留现状项。</summary>
    public const string ConfirmStopTaskNo = "返回，保留任务";

    /// <summary>命令标识对应的菜单文案。</summary>
    /// <param name="kind">命令标识。</param>
    public static string Of(PageCommandKind kind) => kind switch
    {
        PageCommandKind.ApprovePending => Approve,
        PageCommandKind.SubmitTask => Submit,
        PageCommandKind.ClearSettled => Clear,
        PageCommandKind.RenameTask => Rename,
        PageCommandKind.PauseTask => Pause,
        PageCommandKind.ResumeTask => Resume,
        PageCommandKind.RerunBlocked => Rerun,
        PageCommandKind.StopTask => StopTask,
        PageCommandKind.StopExecution => StopExecution,
        _ => Answer,
    };

    /// <summary>交付成功后写出的结果文案。</summary>
    /// <param name="task">已交付的任务号。</param>
    public static string Delivered(TaskId task) => $"{task} 已交付，流程继续推进。";

    /// <summary>点名项文案：节点路径与提问，没有提问时只给节点路径。</summary>
    /// <param name="nodePath">待输入节点的路径。</param>
    /// <param name="question">该节点等待时的提问，可为空。</param>
    public static string PickItem(string nodePath, string? question) =>
        question is { Length: > 0 } text ? $"{nodePath} · {text}" : nodePath;
}