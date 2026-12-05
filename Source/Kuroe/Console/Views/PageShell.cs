using Kuroe.Console.Ports;

namespace Kuroe.Console.Views;

/// <summary>外壳把焦点交给哪一区：对话工作区、主内容、详情区与上下文操作四值。</summary>
internal enum PageShellFocus
{
    /// <summary>对话工作区。</summary>
    Workspace,

    /// <summary>主内容。</summary>
    Main,

    /// <summary>详情区。</summary>
    Detail,

    /// <summary>上下文操作。</summary>
    Operations,
}

/// <summary>外壳各区的落位：正文是否为对话工作区、主内容是否出现、详情区占用的行数与上下文操作列是否适用。
/// 详情区行数为零即收起且不占位。</summary>
/// <param name="Chat">正文是否为对话工作区。</param>
/// <param name="Main">主内容是否出现。</param>
/// <param name="DetailRows">详情区占用的行数，零即收起且不占位。</param>
/// <param name="Operations">上下文操作列是否适用于本页。</param>
internal sealed record PageShell(bool Chat, bool Main, int DetailRows, bool Operations)
{
    /// <summary>详情区是否出现。</summary>
    public bool Detail => DetailRows > 0;

    /// <summary>对话工作区接管正文时的落位：详情区不占位、主内容不出现、上下文操作列让位。</summary>
    public static PageShell Workspace { get; } = new(true, false, 0, false);
}

/// <summary>外壳的区域落位与焦点归属：对话工作区接管正文时详情区不占位、主内容不出现、上下文操作列让位，
/// 焦点交给工作区；其余页面按详情区的块与可用高度取详情区高度，操作列适用于本页，
/// 焦点按页给出的初值与主内容、详情区依次退让。判定与界面库无关，绘制与布局只取用结果。</summary>
internal static class PageShellPolicy
{
    /// <summary>本帧各区的落位。</summary>
    /// <param name="chat">正文是否为对话工作区。</param>
    /// <param name="detail">当前页详情区的块序列。</param>
    /// <param name="availableRows">主内容与详情区共用的可用行数。</param>
    public static PageShell Of(bool chat, IReadOnlyList<IPageBlock> detail, int availableRows) =>
        chat
            ? PageShell.Workspace
            : new PageShell(false, true, PageRegionLayout.DetailRowsOf(availableRows, detail), true);

    /// <summary>焦点落在哪一区：对话工作区接管正文时交给工作区，其余按页给出的初值与两区可用性退让，
    /// 详情区不出现时既不被退让链选中，也不接受页给出的初值。</summary>
    /// <param name="shell">本帧各区的落位。</param>
    /// <param name="preferred">页给出的初始焦点，没有时为空。</param>
    /// <param name="main">主内容是否有可操作条目或可聚焦的条目。</param>
    /// <param name="detail">详情区是否有字段或编辑项。</param>
    public static PageShellFocus FocusOf(PageShell shell, PageFocus? preferred, bool main, bool detail)
    {
        if (shell.Chat)
        {
            return PageShellFocus.Workspace;
        }

        return PageFocusPolicy.Of(preferred, main, detail && shell.Detail) switch
        {
            PageFocus.Main => PageShellFocus.Main,
            PageFocus.Detail when shell.Detail => PageShellFocus.Detail,
            _ => PageShellFocus.Operations,
        };
    }
}