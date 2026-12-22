using Kuroe.Console.ViewComponent;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>助手输入栏的按键：Enter 或 F2 提交并清空，Shift+Enter 换行，空内容不提交。</summary>
public sealed class ChatInputViewTests
{
    [Fact(DisplayName = "Enter 提交并清空输入")]
    public void EnterSubmitsAndClearsTheInput()
    {
        ChatInputView composer = new();
        string? submitted = null;
        composer.Submitted += text => submitted = text;
        composer.Text = "你好";

        Assert.True(composer.NewKeyDownEvent(Key.Enter));

        Assert.Equal("你好", submitted);
        Assert.Equal(string.Empty, composer.Text);
    }

    [Fact(DisplayName = "Shift+Enter 换行而不提交")]
    public void ShiftEnterInsertsALineBreak()
    {
        ChatInputView composer = new();
        string? submitted = null;
        composer.Submitted += text => submitted = text;
        composer.Text = "第一行";

        Assert.True(composer.NewKeyDownEvent(Key.Enter.WithShift));

        Assert.Null(submitted);
        Assert.Contains("\n", composer.Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "F2 也可以提交")]
    public void F2AlsoSubmits()
    {
        ChatInputView composer = new();
        string? submitted = null;
        composer.Submitted += text => submitted = text;
        composer.Text = "用 F2 发送";

        Assert.True(composer.NewKeyDownEvent(Key.F2));

        Assert.Equal("用 F2 发送", submitted);
        Assert.Equal(string.Empty, composer.Text);
    }

    [Fact(DisplayName = "不允许提交时仍可编辑但不发送")]
    public void DisabledSubmissionKeepsTheText()
    {
        ChatInputView composer = new() { CanSubmit = false };
        string? submitted = null;
        composer.Submitted += text => submitted = text;
        composer.Text = "下一句";

        Assert.True(composer.NewKeyDownEvent(Key.Enter));

        Assert.Null(submitted);
        Assert.Equal("下一句", composer.Text);
    }

    [Fact(DisplayName = "Tab 不插入制表符而交给焦点切换")]
    public void TabIsLeftForFocusNavigation()
    {
        ChatInputView composer = new() { Text = "草稿" };

        Assert.False(composer.TabKeyAddsTab);
        Assert.False(composer.NewKeyDownEvent(Key.Tab));
        Assert.False(composer.NewKeyDownEvent(Key.Tab.WithShift));
        Assert.Equal("草稿", composer.Text);
    }

    [Fact(DisplayName = "空内容不提交")]
    public void EmptyInputIsNotSubmitted()
    {
        ChatInputView composer = new();
        string? submitted = null;
        composer.Submitted += text => submitted = text;

        Assert.True(composer.NewKeyDownEvent(Key.Enter));

        Assert.Null(submitted);
    }
}
