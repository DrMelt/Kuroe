using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>助手输入栏的按键：Enter 或 F2 提交并清空，Shift+Enter 换行，空内容不提交。</summary>
public sealed class ChatInputViewTests
{
    [Fact(DisplayName = "Enter 提交并清空输入")]
    public void Enter_submits_and_clears_the_input()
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
    public void Shift_enter_inserts_a_line_break()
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
    public void F2_also_submits()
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
    public void Disabled_submission_keeps_the_text()
    {
        ChatInputView composer = new() { CanSubmit = false };
        string? submitted = null;
        composer.Submitted += text => submitted = text;
        composer.Text = "下一句";

        Assert.True(composer.NewKeyDownEvent(Key.Enter));

        Assert.Null(submitted);
        Assert.Equal("下一句", composer.Text);
    }

    [Fact(DisplayName = "空内容不提交")]
    public void Empty_input_is_not_submitted()
    {
        ChatInputView composer = new();
        string? submitted = null;
        composer.Submitted += text => submitted = text;

        Assert.True(composer.NewKeyDownEvent(Key.Enter));

        Assert.Null(submitted);
    }
}