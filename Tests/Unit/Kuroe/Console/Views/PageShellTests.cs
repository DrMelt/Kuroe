using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>外壳收敛：对话工作区接管正文时详情区不占位、主内容不出现、上下文操作列让位、焦点交给工作区；
/// 其余页面按详情区的块与可用高度取详情区高度，焦点按页给出的初值与两区可用性退让。判定是纯函数。</summary>
public sealed class PageShellTests
{
    private static readonly IPageBlock Fields = new PageFieldBlock(
    [
        new PageField("标签", "取值", Tone.Normal),
        new PageField("另一", "取值", Tone.Normal),
    ]);

    [Fact(DisplayName = "对话工作区接管正文时详情区不占位、主内容不出现、操作列让位")]
    public void The_workspace_takes_over_the_body()
    {
        PageShell shell = PageShellPolicy.Of(chat: true, detail: [Fields], availableRows: 40);

        Assert.True(shell.Chat);
        Assert.False(shell.Main);
        Assert.False(shell.Detail);
        Assert.Equal(0, shell.DetailRows);
        Assert.False(shell.Operations);
        Assert.Equal(PageShell.Workspace, shell);
    }

    [Fact(DisplayName = "对话工作区的焦点交给工作区，与页给出的初值无关")]
    public void The_workspace_takes_the_focus()
    {
        PageShell shell = PageShellPolicy.Of(chat: true, detail: [Fields], availableRows: 40);

        Assert.Equal(PageShellFocus.Workspace, PageShellPolicy.FocusOf(shell, PageFocus.Main, main: true, detail: true));
        Assert.Equal(PageShellFocus.Workspace, PageShellPolicy.FocusOf(shell, null, main: false, detail: false));
    }

    [Fact(DisplayName = "其余页面的详情区高度取内容行数加边框，操作列适用于本页")]
    public void Other_pages_keep_the_detail_rows()
    {
        PageShell shell = PageShellPolicy.Of(chat: false, detail: [Fields], availableRows: 40);

        Assert.False(shell.Chat);
        Assert.True(shell.Main);
        Assert.True(shell.Detail);
        Assert.Equal(2 + PageLabels.FrameRows, shell.DetailRows);
        Assert.True(shell.Operations);
    }

    [Fact(DisplayName = "详情区为空时收起且不占位，焦点不再退到详情区")]
    public void An_empty_detail_takes_no_rows_and_no_focus()
    {
        PageShell shell = PageShellPolicy.Of(chat: false, detail: [], availableRows: 40);

        Assert.False(shell.Detail);
        Assert.Equal(0, shell.DetailRows);
        Assert.Equal(PageShellFocus.Main, PageShellPolicy.FocusOf(shell, null, main: true, detail: true));
        Assert.Equal(PageShellFocus.Operations, PageShellPolicy.FocusOf(shell, null, main: false, detail: true));
        // 页给出的详情区初值同样不作数：详情区不出现时不接管焦点
        Assert.Equal(PageShellFocus.Operations, PageShellPolicy.FocusOf(shell, PageFocus.Detail, main: false, detail: true));
    }

    [Fact(DisplayName = "其余页面的焦点按主内容、详情区与上下文操作依次退让")]
    public void Other_pages_fall_back_through_the_regions()
    {
        PageShell shell = PageShellPolicy.Of(chat: false, detail: [Fields], availableRows: 40);

        Assert.Equal(PageShellFocus.Main, PageShellPolicy.FocusOf(shell, null, main: true, detail: true));
        Assert.Equal(PageShellFocus.Detail, PageShellPolicy.FocusOf(shell, null, main: false, detail: true));
        Assert.Equal(PageShellFocus.Detail, PageShellPolicy.FocusOf(shell, PageFocus.Detail, main: true, detail: true));
        Assert.Equal(
            PageShellFocus.Operations,
            PageShellPolicy.FocusOf(shell, PageFocus.Operations, main: true, detail: true));
    }
}