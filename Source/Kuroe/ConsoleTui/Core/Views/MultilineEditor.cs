using System.Text;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.ConsoleTui.Views;

/// <summary>多行输入的编辑区：可打印字符追加到当前行，退格删除，Enter 换行，
/// 单独一行终止符提交。提交判定交给 <see cref="MultilineBuffer"/>。</summary>
internal sealed class MultilineEditor : View
{
    private readonly MultilineBuffer _buffer = new();
    private readonly StringBuilder _line = new();

    /// <summary>输入结束，参数为提交的文本，取消时为空。</summary>
    public event Action<string?>? Finished;

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.Enter)
        {
            key.Handled = true;
            Enter();

            return true;
        }

        if (key == Key.Backspace)
        {
            if (_line.Length > 0)
            {
                _line.Length--;
                SetNeedsDraw();
            }

            key.Handled = true;

            return true;
        }

        string text = key.AsGrapheme;
        if (text.Length == 0)
        {
            return false;
        }

        _line.Append(text);
        SetNeedsDraw();
        key.Handled = true;

        return true;
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(Tone.Normal));

        string[] lines = [.. _buffer.Text.Split('\n'), _line.ToString()];
        for (int row = 0; row < Viewport.Height && row < lines.Length; row++)
        {
            AddStr(0, row, lines[row]);
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <summary>Enter 一行：终止行提交，其余行追加到缓冲。</summary>
    private void Enter()
    {
        string line = _line.ToString();
        if (MultilineBuffer.IsTerminator(line))
        {
            Finished?.Invoke(_buffer.Submit());

            return;
        }

        _buffer.AppendLine(line);
        _line.Clear();
        SetNeedsDraw();
    }
}