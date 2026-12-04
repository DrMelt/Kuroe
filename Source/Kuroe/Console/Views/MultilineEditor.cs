using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Kuroe.Console.Input;

namespace Kuroe.Console.Views;

#pragma warning disable CS0618

/// <summary>多行输入的编辑区：Text View 承担光标、选区、粘贴、删除与滚动，
/// 本类只接管单独一行终止符的提交判定。可带初值，初值作为已有内容，用户仍可修改。</summary>
internal sealed class MultilineEditor : TextView
{
    /// <param name="initial">初值，可为空。</param>
    public MultilineEditor(string? initial = null)
    {
        Multiline = true;
        WordWrap = false;
        Text = initial ?? string.Empty;
        CanFocus = true;
    }

    /// <summary>输入结束，参数为提交的文本，取消时为空。</summary>
    public event Action<string?>? Finished;

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (key != Key.Enter || !MultilineBuffer.IsTerminator(CurrentLine()))
        {
            return base.OnKeyDown(key);
        }

        key.Handled = true;
        Finished?.Invoke(new MultilineBuffer(Text).Submit());

        return true;
    }

    /// <summary>光标所在行，超出行数时为空串。</summary>
    private string CurrentLine()
    {
        string[] lines = Text.ReplaceLineEndings("\n").Split('\n');

        return CurrentRow >= 0 && CurrentRow < lines.Length ? lines[CurrentRow] : string.Empty;
    }
}

#pragma warning restore CS0618
