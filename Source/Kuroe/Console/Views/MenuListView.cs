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
    /// <summary>菜单一次最多展示的行数，超出时滚动。</summary>
    public const int MaxRows = 20;

    private readonly IReadOnlyList<T> _choices;
    private readonly Func<T, string> _label;
    private readonly MenuCursor _cursor;
    private readonly Action<int>? _scrollBody;

    /// <param name="choices">选项，按显示顺序。</param>
    /// <param name="label">取选项文案。</param>
    /// <param name="scrollBody">正文滚动回调，空表示不处理正文滚动键。</param>
    public MenuListView(IReadOnlyList<T> choices, Func<T, string> label, Action<int>? scrollBody = null)
    {
        _choices = choices;
        _label = label;
        _cursor = new MenuCursor(choices.Count);
        _scrollBody = scrollBody;
        CanFocus = true;
    }

    /// <summary>当前项序号。</summary>
    public int Index => _cursor.Index;

    /// <summary>Enter 接受当前项，参数为序号。</summary>
    public event Action<int>? Picked;

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (_scrollBody is { } scroll && key == Key.CursorUp.WithCtrl)
        {
            scroll(-1);
            key.Handled = true;

            return true;
        }

        if (_scrollBody is { } down && key == Key.CursorDown.WithCtrl)
        {
            down(1);
            key.Handled = true;

            return true;
        }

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

        if (_cursor.Move(pressed, Math.Max(1, Viewport.Height)))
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

        int first = FirstVisible(_cursor.Index, _choices.Count, Viewport.Height);
        for (int row = 0; row < Viewport.Height && first + row < _choices.Count; row++)
        {
            int index = first + row;
            bool current = index == _cursor.Index;
            SetAttribute(ToneAdapter.ToAttribute(current ? Tone.Key : Tone.Menu));
            AddStr(0, row, current ? "> " : "  ");
            AddStr(2, row, _label(_choices[index]));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <summary>当前项所在窗口的首行：当前项始终落在可见区内，窗口不越过首尾。</summary>
    /// <param name="index">当前项序号。</param>
    /// <param name="count">选项数。</param>
    /// <param name="rows">可见行数。</param>
    internal static int FirstVisible(int index, int count, int rows)
    {
        if (rows <= 0 || count <= rows)
        {
            return 0;
        }

        return Math.Clamp(index - rows + 1, 0, count - rows);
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