using Kuroe.Presentation;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console;

/// <summary>会话管理菜单选出的动作：切换到已有本地会话，或关闭一个本地会话。</summary>
internal abstract record TuiSessionMenuAction
{
    /// <summary>切换到该本地工作目录。</summary>
    /// <param name="WorkingDirectory">本地工作目录。</param>
    public sealed record Switch(string WorkingDirectory) : TuiSessionMenuAction;

    /// <summary>关闭该本地会话；关闭当前会话时由启动器切换界面。</summary>
    /// <param name="WorkingDirectory">本地工作目录。</param>
    /// <param name="Current">是否为当前界面正在使用的会话。</param>
    public sealed record Close(string WorkingDirectory, bool Current) : TuiSessionMenuAction;
}

/// <summary>本地会话管理的交互流程：列出已保留的本地会话，选一项后切换或关闭，关闭前再确认。</summary>
internal static class TuiSessionMenu
{
    /// <summary>会话列表的标题。</summary>
    public const string Title = "本地会话管理";

    /// <summary>选中会话后的操作选择标题。</summary>
    public const string ActionTitle = "会话操作";

    /// <summary>切换会话的选项。</summary>
    public const string SwitchChoice = "切换到此会话";

    /// <summary>关闭会话的选项。</summary>
    public const string CloseChoice = "关闭此会话";

    /// <summary>关闭会话前的确认标题。</summary>
    public const string ConfirmCloseTitle = "关闭这个本地会话？其中未完成的任务会停止、保存并释放占用";

    /// <summary>关闭会话确认项。</summary>
    public const string ConfirmCloseYes = "确认关闭会话";

    /// <summary>关闭会话保留现状项。</summary>
    public const string ConfirmCloseNo = "返回，保留会话";

    /// <summary>当前没有本地会话时的提示。</summary>
    public const string Empty = "当前没有本地会话。";

    /// <summary>关闭会话后的结果文案。</summary>
    /// <param name="workingDirectory">被关闭的工作目录。</param>
    public static string Closed(string workingDirectory) => $"已关闭本地会话：{workingDirectory}";

    /// <summary>一条会话的展示文案：当前标记、工作目录与连接状态。</summary>
    /// <param name="session">本地会话信息。</param>
    public static string Label(TuiSessionInfo session) =>
        $"{(session.Current ? "● " : "  ")}{session.WorkingDirectory} · {ServerStatusLines.Text(session.Connection)}";

    /// <summary>选择管理动作，取消或拒绝关闭时返回空。</summary>
    /// <param name="sessions">本地会话管理端口。</param>
    /// <param name="interaction">交互端口。</param>
    public static TuiSessionMenuAction? Choose(ITuiSessionManagement sessions, IInteractionPort interaction)
    {
        IReadOnlyList<TuiSessionInfo> local = sessions.LocalSessions;
        if (local.Count == 0)
        {
            return null;
        }

        MenuChoice<TuiSessionInfo> picked = interaction.Choose(Title, local, Label, cancel: local[0]);
        if (picked.Canceled)
        {
            return null;
        }

        MenuChoice<string> action = interaction.Choose(
            ActionTitle,
            [SwitchChoice, CloseChoice],
            choice => choice,
            cancel: string.Empty);
        if (action.Canceled)
        {
            return null;
        }

        if (!string.Equals(action.Value, CloseChoice, StringComparison.Ordinal))
        {
            return new TuiSessionMenuAction.Switch(picked.Value.WorkingDirectory);
        }

        return interaction.Confirm(ConfirmCloseTitle, ConfirmCloseYes, ConfirmCloseNo)
            ? new TuiSessionMenuAction.Close(picked.Value.WorkingDirectory, picked.Value.Current)
            : null;
    }
}
