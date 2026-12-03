using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页面上一条可用命令的标识。容器只按标识分派，不解释命令含义。</summary>
internal enum PageCommandKind
{
    /// <summary>回答任务里等待输入的节点。</summary>
    AnswerPending,

    /// <summary>一次批准任务里全部等待批准的节点。</summary>
    ApprovePending,
}

/// <summary>页命令文案的唯一来源：命令标识对应的菜单文案、点名标题与点名项、回答输入标题与交付结果都只在这里出现。</summary>
internal static class CommandLabels
{
    /// <summary>回答待输入节点的菜单文案。</summary>
    public const string Answer = "回答等待输入的节点";

    /// <summary>一次批准全部待批准节点的菜单文案。</summary>
    public const string Approve = "批准全部待批准节点";

    /// <summary>多个待输入节点时的点名标题。</summary>
    public const string Pick = "选择要回答的节点";

    /// <summary>回答输入的标题。</summary>
    public const string AnswerTitle = "回答等待输入的内容";

    /// <summary>命令标识对应的菜单文案。</summary>
    /// <param name="kind">命令标识。</param>
    public static string Of(PageCommandKind kind) => kind switch
    {
        PageCommandKind.ApprovePending => Approve,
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