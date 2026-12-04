using System.Text;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.ConsoleTui.Views;

/// <summary>多行输入的编辑区：可打印字符追加到当前行，退格删除，Enter 换行，
/// 单独一行终止符提交。可带初值，初值进入缓冲区作为已有内容，退格到行首时逐行取回改写。
/// 提交判定交给 <see cref="MultilineBuffer"/>。</summary>
internal sealed class MultilineEditor : View
{
    private readonly MultilineBuffer _buffer;
    private readonly StringBuilder _line = new();

    /// <summary>可带初值的编辑区，初值预填为已有内容。</summary>
    /// <param name="initial">初值，可为空。</param>
    public MultilineEditor(string? initial = null) => _buffer = new MultilineBuffer(initial);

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
            key.Handled = true;
            Backspace();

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

        // 缓冲区每行都以换行结尾，末段是空串，换成尚未结束的当前行
        string[] lines = [.. _buffer.Text.Split('\n')[..^1], _line.ToString()];
        for (int row = 0; row < Viewport.Height && row < lines.Length; row++)
        {
            AddStr(0, row, lines[row]);
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <summary>退格：当前行有字符即删末字，已在行首则取回上一行接着改写。</summary>
    private void Backspace()
    {
        if (_line.Length > 0)
        {
            _line.Length--;
            SetNeedsDraw();

            return;
        }

        if (_buffer.TryTakeLastLine(out string previous))
        {
            _line.Append(previous);
            SetNeedsDraw();
        }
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