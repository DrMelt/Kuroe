using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Input;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>带框选择的列表控件：方向键、翻页与首末键移动当前项，Enter 接受，按键由列表自身处理。
/// 移动判定交给 <see cref="MenuCursor"/>，这里只把按键折成判定并把当前项画出来。</summary>
/// <typeparam name="T">选项类型。</typeparam>
internal sealed class MenuListView<T> : View
{
    private readonly IReadOnlyList<T> _choices;
    private readonly Func<T, string> _label;
    private readonly MenuCursor _cursor;

    /// <param name="choices">选项，按显示顺序。</param>
    /// <param name="label">取选项文案。</param>
    public MenuListView(IReadOnlyList<T> choices, Func<T, string> label)
    {
        _choices = choices;
        _label = label;
        _cursor = new MenuCursor(choices.Count);
        CanFocus = true;
    }

    /// <summary>当前项序号。</summary>
    public int Index => _cursor.Index;

    /// <summary>Enter 接受当前项，参数为序号。</summary>
    public event Action<int>? Picked;

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (_cursor.IsEmpty)
        {
            return false;
        }

        if (key == Key.Enter)
        {
            key.Handled = true;
            Picked?.Invoke(_cursor.Index);

            return true;
        }

        if (ToMenuKey(key) is not { } pressed)
        {
            return false;
        }

        if (_cursor.Move(pressed))
        {
            SetNeedsDraw();
        }

        key.Handled = true;

        return true;
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        for (int row = 0; row < Viewport.Height && row < _choices.Count; row++)
        {
            bool current = row == _cursor.Index;
            SetAttribute(ToneAdapter.ToAttribute(current ? Tone.Key : Tone.Menu));
            AddStr(0, row, current ? "> " : "  ");
            AddStr(2, row, _label(_choices[row]));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <summary>把界面库的键折成菜单判定，未识别的键返回空。</summary>
    private static MenuKey? ToMenuKey(Key key)
    {
        if (key == Key.CursorUp)
        {
            return MenuKey.Up;
        }

        if (key == Key.CursorDown)
        {
            return MenuKey.Down;
        }

        if (key == Key.PageUp)
        {
            return MenuKey.PageUp;
        }

        if (key == Key.PageDown)
        {
            return MenuKey.PageDown;
        }

        if (key == Key.Home)
        {
            return MenuKey.Home;
        }

        return key == Key.End ? MenuKey.End : null;
    }
}