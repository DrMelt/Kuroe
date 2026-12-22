using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Kuroe.Presentation.Contract;
using Kuroe.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>发送按钮：固定画出 [ 发送 ]，Enter、空格或鼠标单击请求提交。</summary>
internal sealed class ChatSendView : View
{
    public ChatSendView()
    {
        CanFocus = true;
        Width = PageLabels.ChatSendWidth;
        Height = 1;
    }

    /// <summary>按钮被请求按下。</summary>
    public event Action? Pressed;

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.Enter || key == Key.Space)
        {
            Pressed?.Invoke();
            key.Handled = true;

            return true;
        }

        return base.OnKeyDown(key);
    }

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse mouse)
    {
        if (mouse.IsSingleClicked)
        {
            SetFocus();
            Pressed?.Invoke();
            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);
        SetAttribute(ToneAdapter.ToAttribute(Tone.Key));
        AddStr(0, 0, $"[ {AssistantLines.SendButton} ]");
        SetAttribute(TuiAttribute.Default);

        return true;
    }
}
