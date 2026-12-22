using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

#pragma warning disable CS0618 // TextView 仍是当前多行输入的标准控件。

/// <summary>输入栏：TextView 承担编辑与滚动，Enter 或 F2 提交，Shift+Enter 换行，Tab 交给焦点切换。</summary>
internal sealed class ChatInputView : TextView
{
    public ChatInputView()
    {
        Multiline = true;
        WordWrap = true;
        TabKeyAddsTab = false;
        CanFocus = true;
    }

    /// <summary>输入提交，参数为非空文本。</summary>
    public event Action<string>? Submitted;

    /// <summary>当前是否允许提交，忙碌时仍可编辑但不能发送。</summary>
    public bool CanSubmit { get; set; } = true;

    /// <summary>提交当前内容，空内容不提交。</summary>
    public void Submit()
    {
        if (ReadOnly || !CanSubmit)
        {
            return;
        }

        string? input = MultilineText.Submitted(Text);
        if (input is null || string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        Text = string.Empty;
        Submitted?.Invoke(input);
    }

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (ReadOnly)
        {
            return base.OnKeyDown(key);
        }

        if (key == Key.Enter || key == Key.Enter.WithCtrl || key == Key.F2)
        {
            Submit();
            key.Handled = true;

            return true;
        }

        if (key == Key.Enter.WithShift)
        {
            InsertText("\n");
            key.Handled = true;

            return true;
        }

        return base.OnKeyDown(key);
    }
}

#pragma warning restore CS0618
