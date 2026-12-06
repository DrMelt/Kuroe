using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Ports;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>按色调逐行画出的文本区。可滚动模式下按方向键与翻页键移动视口，
/// 鼠标滚轮同样移动视口，行数由外部高度约束。</summary>
internal sealed class ToneLinesView : View
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    private readonly bool _scrollable;
    private IReadOnlyList<ContentLine> _lines = [];
    private int _offset;

    /// <summary>固定文本区，不处理滚动。</summary>
    public ToneLinesView()
        : this(false)
    {
    }

    /// <summary>按是否可滚动创建。</summary>
    /// <param name="scrollable">是否可滚动。</param>
    public ToneLinesView(bool scrollable)
    {
        _scrollable = scrollable;
        if (scrollable)
        {
            CanFocus = true;
            ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        }
    }

    /// <summary>视图已到自身滚动边界或自身不滚动时，请求所在区域滚动，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <summary>当前滚动偏移，首行为 0。</summary>
    public int Offset => _offset;

    /// <summary>内容行数。</summary>
    public int ContentRows => _lines.Count;

    /// <summary>换一组行并重绘，偏移钳制到新的可滚动范围。</summary>
    /// <param name="lines">内容行。</param>
    public void Show(IReadOnlyList<ContentLine> lines)
    {
        _lines = lines;
        SetContentHeight(_lines.Count);
        ScrollTo(Offset);
        SetNeedsDraw();
    }

    /// <summary>按行滚动。</summary>
    /// <param name="lines">向下为正的行数。</param>
    public void ScrollBy(int lines) => ScrollTo(Offset + lines);

    /// <summary>滚动到指定行，范围不越过内容首尾。</summary>
    /// <param name="offset">目标偏移。</param>
    public void ScrollTo(int offset)
    {
        int max = Math.Max(0, ContentRows - Math.Max(0, Viewport.Height));
        int next = Math.Clamp(offset, 0, max);
        if (next == _offset)
        {
            return;
        }

        _offset = next;
        Viewport = Viewport with { Y = next };
        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (!_scrollable)
        {
            return base.OnKeyDown(key);
        }

        if (key == Key.CursorUp)
        {
            ScrollBy(-1);
        }
        else if (key == Key.CursorDown)
        {
            ScrollBy(1);
        }
        else if (key == Key.PageUp)
        {
            ScrollBy(-PageRows());
        }
        else if (key == Key.PageDown)
        {
            ScrollBy(PageRows());
        }
        else if (key == Key.Home)
        {
            ScrollTo(0);
        }
        else if (key == Key.End)
        {
            ScrollTo(ContentRows);
        }
        else
        {
            return base.OnKeyDown(key);
        }

        key.Handled = true;

        return true;
    }

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse mouse)
    {
        if ((mouse.Flags & MouseFlags.WheeledUp) != 0)
        {
            int lines = -WheelRows;
            if (_scrollable)
            {
                ScrollBy(lines);
            }
            else
            {
                ScrollRequested?.Invoke(lines);
            }

            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            int lines = WheelRows;
            if (_scrollable)
            {
                ScrollBy(lines);
            }
            else
            {
                ScrollRequested?.Invoke(lines);
            }

            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }

    /// <summary>视口高度变化后重新钳制偏移，内容收缩时落到新的末页。</summary>
    /// <param name="e">视口变化参数。</param>
    protected override void OnViewportChanged(DrawEventArgs e)
    {
        base.OnViewportChanged(e);
        if (_scrollable)
        {
            ScrollTo(Offset);
        }
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        int rows = Math.Max(0, Viewport.Height);
        for (int row = 0; row < rows; row++)
        {
            int index = _offset + row;
            if (index >= _lines.Count)
            {
                break;
            }

            ContentLine line = _lines[index];
            SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            AddStr(0, row, Pad(line.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    private int PageRows() => Math.Max(1, Viewport.Height - 1);

    private string Pad(string text)
    {
        int width = Math.Max(0, Viewport.Width);
        int columns = text.GetColumns();

        return columns >= width ? text : text + new string(' ', width - columns);
    }
}