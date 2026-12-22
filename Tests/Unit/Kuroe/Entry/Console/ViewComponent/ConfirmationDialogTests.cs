using Kuroe.Presentation.Contract;
using Kuroe.Console.ViewComponent;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>确认窗口按保留现状、确认项的顺序排列按钮，默认停在保留现状；
/// 非泛型 Dialog 回传按钮序号，序号含义与 Confirmation 一致。</summary>
public sealed class ConfirmationDialogTests
{
    [Fact(DisplayName = "确认窗口按钮按保留现状、确认项排列，默认停在保留现状")]
    public void TheDialogOrdersButtonsAndDefaultsToKeepingTheStatusQuo()
    {
        using TuiInteractionPort.ConfirmationDialog dialog = NewDialog();

        Assert.Equal(["← 返回主菜单", "× 确认退出"], [.. dialog.Buttons.Select(button => button.Title)]);
        Assert.False(dialog.Buttons[1].IsDefault);
        Assert.True(dialog.Buttons[0].IsDefault);
        Assert.Same(dialog.Buttons[0], dialog.DefaultAcceptView);
    }

    [Fact(DisplayName = "接受确认项返回确认序号")]
    public void AcceptingTheConfirmButtonReturnsTheConfirmIndex()
    {
        using TuiInteractionPort.ConfirmationDialog dialog = NewDialog();

        dialog.Buttons[1].InvokeCommand(Command.Accept);

        Assert.Equal(1, dialog.Result);
        Assert.True(Confirmation.Accepted(dialog.Result!.Value, canceled: false));
    }

    [Fact(DisplayName = "接受保留现状项返回保留序号")]
    public void AcceptingTheKeepButtonReturnsTheKeepIndex()
    {
        using TuiInteractionPort.ConfirmationDialog dialog = NewDialog();

        dialog.Buttons[0].InvokeCommand(Command.Accept);

        Assert.Equal(0, dialog.Result);
        Assert.False(Confirmation.Accepted(dialog.Result!.Value, canceled: false));
    }

    private static TuiInteractionPort.ConfirmationDialog NewDialog() =>
        new("退出程序？未完成的任务会保存为暂停", new Confirmation("× 确认退出", "← 返回主菜单"));
}
