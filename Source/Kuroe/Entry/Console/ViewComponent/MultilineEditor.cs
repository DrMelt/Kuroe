using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

#pragma warning disable CS0618

/// <summary>多行输入的编辑区：Text View 承担光标、选区、粘贴、删除与滚动，
/// 本类只接管提交键：F2 或 Ctrl+Enter 提交，Esc 取消，Enter 始终换行。可带初值，初值作为已有内容，用户仍可修改。</summary>
internal sealed class MultilineEditor : TextView
{
    /// <summary>建立一个空编辑区。</summary>
    public MultilineEditor()
        : this(null)
    {
    }

    /// <param name="initial">初值，可为空。</param>
    public MultilineEditor(string? initial)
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
        if (key != Key.F2 && key != Key.Enter.WithCtrl)
        {
            return base.OnKeyDown(key);
        }

        key.Handled = true;
        Finished?.Invoke(MultilineText.Submitted(Text));

        return true;
    }
}

#pragma warning restore CS0618
