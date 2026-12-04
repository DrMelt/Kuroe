using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>页面正文的显示区：逐行按色调画出内容行，行可以携带动作。可获焦点，方向键与翻页键移动当前行，
/// Enter 或空格激活当前行，鼠标单击选中行，双击激活行，滚轮滚动正文。页面标题在专用标题行显示，不进入滚动内容。</summary>
internal sealed class PageBodyView : View
{
    private IReadOnlyList<PageRow> _rows = [];
    private int _selected = -1;

    public PageBodyView()
    {
        CanFocus = true;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>当前行动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRow>? RowActivated;

    /// <summary>当前行序号，没有正文行时为 -1。</summary>
    public int SelectedIndex => _selected;

    /// <summary>当前行，没有正文行时为空。</summary>
    public PageRow? SelectedRow => _selected >= 0 && _selected < _rows.Count ? _rows[_selected] : null;

    /// <summary>换一组正文行并重绘，当前行回到第一行，滚动位置回到顶部。</summary>
    /// <param name="rows">正文行。</param>
    public void Show(IReadOnlyList<PageRow> rows)
    {
        _rows = rows;
        _selected = FirstActionable(rows);
        SetContentHeight(Math.Max(0, rows.Count));
        Viewport = Viewport with { Y = 0 };
        SetNeedsDraw();
    }

    /// <summary>按行滚动正文，滚动范围不越过内容首尾。</summary>
    /// <param name="lines">向下为正的行数。</param>
    public void ScrollBy(int lines) => ScrollTo(Viewport.Y + lines);

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.CursorUp)
        {
            MoveSelection(-1);
        }
        else if (key == Key.CursorDown)
        {
            MoveSelection(1);
        }
        else if (key == Key.PageUp)
        {
            MoveSelection(-PageRows());
        }
        else if (key == Key.PageDown)
        {
            MoveSelection(PageRows());
        }
        else if (key == Key.Home)
        {
            Select(0);
        }
        else if (key == Key.End)
        {
            Select(_rows.Count - 1);
        }
        else if (key == Key.Enter || key == Key.Space)
        {
            ActivateSelected();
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
            ScrollBy(-PageRows());
            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollBy(PageRows());
            mouse.Handled = true;

            return true;
        }

        if ((mouse.IsSingleClicked || mouse.IsDoubleClicked)
            && mouse.Position is { } position
            && HitRow(position.Y) is { } row)
        {
            Select(row);
            if (mouse.IsDoubleClicked)
            {
                ActivateSelected();
            }

            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        int rows = Math.Max(0, Viewport.Height);
        for (int row = 0; row < rows && Viewport.Y + row < _rows.Count; row++)
        {
            int index = Viewport.Y + row;
            PageRow pageRow = _rows[index];
            if (index == _selected)
            {
                SetAttributeForRole(HasFocus ? VisualRole.Focus : VisualRole.Active);
            }
            else
            {
                SetAttribute(ToneAdapter.ToAttribute(pageRow.Tone));
            }

            AddStr(0, row, Pad(pageRow.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <inheritdoc/>
    protected override void OnHasFocusChanged(bool newHasFocus, View? previousFocusedView, View? focusedView) =>
        SetNeedsDraw();

    private int PageRows() => Math.Max(1, Viewport.Height - 1);

    private static int FirstActionable(IReadOnlyList<PageRow> rows)
    {
        for (int index = 0; index < rows.Count; index++)
        {
            if (rows[index].Action is not null)
            {
                return index;
            }
        }

        return rows.Count > 0 ? 0 : -1;
    }

    private int? HitRow(int viewportRow)
    {
        int row = Viewport.Y + viewportRow;

        return row >= 0 && row < _rows.Count ? row : null;
    }

    private void MoveSelection(int delta) => Select(_selected + delta);

    private void Select(int index)
    {
        if (_rows.Count == 0)
        {
            _selected = -1;

            return;
        }

        _selected = Math.Clamp(index, 0, _rows.Count - 1);
        EnsureVisible();
        SetNeedsDraw();
    }

    private void ActivateSelected()
    {
        if (SelectedRow is { Action: not null } row)
        {
            RowActivated?.Invoke(row);
        }
    }

    private void EnsureVisible()
    {
        int height = Math.Max(0, Viewport.Height);
        if (height == 0)
        {
            return;
        }

        int top = Viewport.Y;
        if (_selected < top)
        {
            top = _selected;
        }
        else if (_selected >= top + height)
        {
            top = _selected - height + 1;
        }

        ScrollTo(top);
    }

    private void ScrollTo(int offset)
    {
        int max = Math.Max(0, _rows.Count - Math.Max(0, Viewport.Height));
        int next = Math.Clamp(offset, 0, max);
        if (next == Viewport.Y)
        {
            return;
        }

        Viewport = Viewport with { Y = next };
        SetNeedsDraw();
    }

    private string Pad(string text)
    {
        int width = Math.Max(0, Viewport.Width);

        return text.Length >= width ? text : text.PadRight(width);
    }
}

/// <summary>通知与诊断的显示区：首行是区块标题，其后保留最近若干行，每来一行重绘。
/// 可见行数与保留行数对齐，刚冲刷的一行始终可见；可见行数不足时与末行对齐，先舍去最早的。</summary>
/// <remarks>按给出的保留行数创建。</remarks>
/// <param name="limit">保留的行数，0 表示只显示区块标题。</param>
internal sealed class NoticeLogView(int limit) : View
{
    /// <summary>默认保留的行数，超出时丢弃最早的。</summary>
    public const int Capacity = NoticeRows.Capacity;

    private readonly Queue<ContentLine> _lines = new();
    private readonly int _limit = Math.Max(0, limit);

    /// <summary>按默认保留行数创建。</summary>
    public NoticeLogView()
        : this(Capacity)
    {
    }

    /// <summary>保留的行数。</summary>
    public int Limit => _limit;

    /// <summary>追加一行并重绘。</summary>
    public void Append(string text, Tone tone)
    {
        _lines.Enqueue(new ContentLine(text, tone));
        while (_lines.Count > _limit)
        {
            _lines.Dequeue();
        }

        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(Tone.Section));
        AddStr(0, 0, PageLabels.NoticeSection);

        ContentLine[] lines = [.. _lines];
        int rows = Math.Max(0, Viewport.Height - PageLabels.SectionRows);
        int shown = Math.Min(rows, lines.Length);
        int first = NoticeRows.FirstVisible(lines.Length, rows);
        for (int index = 0; index < shown; index++)
        {
            ContentLine line = lines[first + index];
            SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            AddStr(0, PageLabels.SectionRows + index, line.Text);
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }
}