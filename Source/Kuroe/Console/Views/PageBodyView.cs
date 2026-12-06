using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>页面正文的条目显示区：逐行按色调画出清单条目，条目可以携带动作。可获焦点，
/// 方向键在带动作的条目之间移动当前条目，Enter 或空格激活当前条目，鼠标单击选中，双击激活。
/// 字段块与清单条目块都由它承载，块标题作为首行画出且不参与选中；只读条目不参与选中，点击与按键都不改变选中。
/// 页面标题在专用标题行显示，不进入滚动内容。条目视图自身按内容取高时由所在区域整体滚动，
/// 翻页键与首尾键交给区域，滚轮到边界时同样交给区域。</summary>
internal sealed class PageBodyView : View
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    private IReadOnlyList<PageEntry> _entries = [];
    private string? _title;
    private int _selected = -1;

    public PageBodyView()
    {
        CanFocus = true;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>当前条目携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>当前选中行变化，行号是包含块标题的内容行号。</summary>
    public event Action<int>? SelectionMoved;

    /// <summary>视图已到自身滚动边界，请求所在区域滚动，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <summary>翻页键与首尾键是否交给所在区域，由区域承载整体滚动。</summary>
    public bool ScrollsParent { get; set; }

    /// <summary>当前条目序号，没有条目时为 -1。</summary>
    public int SelectedIndex => _selected;

    /// <summary>当前条目，没有条目时为空。</summary>
    public PageEntry? SelectedEntry => _selected >= 0 && _selected < _entries.Count ? _entries[_selected] : null;

    /// <summary>当前选中行在块内的内容行号，没有条目时为 0。</summary>
    public int SelectedContentRow => _selected < 0 ? 0 : _selected + TitleRowCount;

    /// <summary>换一组条目并重绘：带稳定标识的条目按标识复原选中项，否则按原序号钳制，
    /// 再否则回到首个可操作条目。刷新、命令执行、返回上级与直接切换入口都走这同一处。</summary>
    /// <param name="entries">清单条目。</param>
    /// <param name="title">块标题，没有时为空。标题作为首行画出，不参与选中。</param>
    public void Show(IReadOnlyList<PageEntry> entries, string? title = null)
    {
        int previousOffset = Viewport.Y;
        string? key = _selected >= 0 && _selected < _entries.Count ? _entries[_selected].Key : null;
        _entries = entries;
        _title = title is { Length: > 0 } text ? text : null;
        _selected = PageSelection.Restore(entries, key, _selected);
        SetContentHeight(ContentRows);
        Viewport = Viewport with { Y = PageSelection.Scroll(previousOffset, ContentRows, Viewport.Height) };
        SetNeedsDraw();
    }

    /// <summary>正文占用的行数：块标题行加条目行。</summary>
    private int ContentRows => _entries.Count + (_title is null ? 0 : 1);

    /// <summary>按行滚动正文，滚动范围不越过内容首尾。</summary>
    /// <param name="lines">向下为正的行数。</param>
    /// <returns>视图位置是否改变。</returns>
    public bool ScrollBy(int lines) => ScrollTo(Viewport.Y + lines);

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (ScrollsParent
            && (key == Key.PageUp || key == Key.PageDown || key == Key.Home || key == Key.End))
        {
            return base.OnKeyDown(key);
        }

        bool handled;
        if (key == Key.CursorUp)
        {
            handled = MoveSelection(-1);
        }
        else if (key == Key.CursorDown)
        {
            handled = MoveSelection(1);
        }
        else if (key == Key.PageUp)
        {
            handled = MoveSelection(-PageRows());
        }
        else if (key == Key.PageDown)
        {
            handled = MoveSelection(PageRows());
        }
        else if (key == Key.Home)
        {
            handled = Select(PageSelection.FirstActionable(_entries));
        }
        else if (key == Key.End)
        {
            handled = Select(PageSelection.LastActionable(_entries));
        }
        else if (key == Key.Enter || key == Key.Space)
        {
            handled = ActivateSelected();
        }
        else
        {
            return base.OnKeyDown(key);
        }

        if (!handled)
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
            if (!ScrollBy(lines))
            {
                ScrollRequested?.Invoke(lines);
            }

            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            int lines = WheelRows;
            if (!ScrollBy(lines))
            {
                ScrollRequested?.Invoke(lines);
            }

            mouse.Handled = true;

            return true;
        }

        if ((mouse.IsSingleClicked || mouse.IsDoubleClicked)
            && mouse.Position is { } position
            && HitRow(position.Y) is { } row
            && PageSelection.Selectable(_entries[row]))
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
        for (int row = 0; row < rows && Viewport.Y + row < ContentRows; row++)
        {
            int content = Viewport.Y + row;
            if (content < TitleRowCount)
            {
                SetAttribute(ToneAdapter.ToAttribute(Tone.Section));
                AddStr(0, row, Pad(_title ?? string.Empty));

                continue;
            }

            PageEntry entry = _entries[content - TitleRowCount];
            if (content - TitleRowCount == _selected)
            {
                SetAttributeForRole(HasFocus ? VisualRole.Focus : VisualRole.Active);
            }
            else
            {
                SetAttribute(ToneAdapter.ToAttribute(entry.Tone));
            }

            AddStr(0, row, Pad(entry.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <inheritdoc/>
    protected override void OnHasFocusChanged(bool newHasFocus, View? previousFocusedView, View? focusedView) =>
        SetNeedsDraw();

    /// <summary>视口高度变化后钳制内部偏移；条目按内容取高时内部偏移回到 0，滚动交给所在区域。</summary>
    /// <param name="e">视口变化参数。</param>
    protected override void OnViewportChanged(DrawEventArgs e)
    {
        base.OnViewportChanged(e);
        int max = Math.Max(0, ContentRows - Math.Max(0, Viewport.Height));
        if (Viewport.Y > max)
        {
            Viewport = Viewport with { Y = max };
        }
    }

    /// <summary>块标题占用的行数：有标题时一行。</summary>
    private int TitleRowCount => _title is null ? 0 : 1;

    private int PageRows() => Math.Max(1, Viewport.Height - 1);

    private int? HitRow(int viewportRow)
    {
        int index = Viewport.Y + viewportRow - TitleRowCount;

        return index >= 0 && index < _entries.Count ? index : null;
    }

    private bool MoveSelection(int delta)
    {
        if (delta == 0 || _entries.Count == 0)
        {
            return false;
        }

        int next = _selected;
        int step = Math.Sign(delta);
        for (int count = 0; count < Math.Abs(delta); count++)
        {
            int candidate;
            if (step > 0)
            {
                candidate = PageSelection.Next(_entries, next);
            }
            else if (next < 0)
            {
                candidate = PageSelection.LastActionable(_entries);
            }
            else
            {
                candidate = PageSelection.Previous(_entries, next);
            }

            if (candidate < 0 || candidate == next)
            {
                break;
            }

            next = candidate;
        }

        return Select(next);
    }

    private bool Select(int index)
    {
        if (index < 0 || index >= _entries.Count || !PageSelection.Selectable(_entries[index]))
        {
            return false;
        }

        if (index == _selected)
        {
            return false;
        }

        _selected = index;
        EnsureVisible();
        SetNeedsDraw();
        SelectionMoved?.Invoke(SelectedContentRow);

        return true;
    }

    private bool ActivateSelected()
    {
        if (SelectedEntry is { Action: { } action })
        {
            ActionInvoked?.Invoke(action);

            return true;
        }

        return false;
    }

    private void EnsureVisible()
    {
        int height = Math.Max(0, Viewport.Height);
        if (height == 0)
        {
            return;
        }

        int content = _selected + TitleRowCount;
        int top = Viewport.Y;
        if (content < top)
        {
            top = content;
        }
        else if (content >= top + height)
        {
            top = content - height + 1;
        }

        ScrollTo(top);
    }

    private bool ScrollTo(int offset)
    {
        int max = Math.Max(0, ContentRows - Math.Max(0, Viewport.Height));
        int next = Math.Clamp(offset, 0, max);
        if (next == Viewport.Y)
        {
            return false;
        }

        Viewport = Viewport with { Y = next };
        SetNeedsDraw();

        return true;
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