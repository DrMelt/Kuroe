using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Contract;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>过程时间线：按项的顺序画出折叠头部，展开项画出完整正文并按宽度换行。
/// 视图保留自身视口滚动，折叠只改变本视图内容，不触发所在区域重新排布。
/// 头部可选中，Enter、空格或双击切换展开，左右键折叠与展开，翻页键与滚轮滚动正文。</summary>
internal sealed class ProcessTimelineView : View
{
    private const string CollapsedGlyph = "▸";
    private const string ExpandedGlyph = "▾";
    private const int BodyIndent = 2;
    private const int WheelRows = 3;

    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private IReadOnlyList<PageTimelineItem> _items = [];
    private List<TimelineRow> _rows = [];
    private Dictionary<string, int> _headerRows = new(StringComparer.Ordinal);
    private string? _segmentKey;
    private string? _selectedKey;
    private int _builtWidth = -1;
    private bool _dirty = true;
    private bool _stickToBottom;

    public ProcessTimelineView()
    {
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>当前正文行数，展开项按换行后的行数计入。</summary>
    public int ContentRows
    {
        get
        {
            BuildRows();

            return _rows.Count;
        }
    }

    /// <summary>当前选中头部在正文中的行号，没有选中时为空。</summary>
    public int? SelectedRow
    {
        get
        {
            BuildRows();

            return _selectedKey is { } key && _headerRows.TryGetValue(key, out int row) ? row : null;
        }
    }

    /// <summary>当前选中头部的稳定标识，没有项时为空。</summary>
    public string? SelectedKey => _selectedKey;

    /// <summary>换一组时间线项。同一段标识内保留展开项与当前选中项，段标识变化时重置。</summary>
    /// <param name="segment">时间线段。</param>
    public void Show(PageSegment.Timeline segment)
    {
        bool pageChanged = segment.Key is null
            || !string.Equals(_segmentKey, segment.Key, StringComparison.Ordinal);
        bool followsTail = !pageChanged
            && _rows.Count > 0
            && Viewport.Y + Math.Max(0, Viewport.Height) >= _rows.Count;
        if (pageChanged)
        {
            _segmentKey = segment.Key;
            _expanded.Clear();
            _known.Clear();
            _selectedKey = null;
            _stickToBottom = false;
            Viewport = Viewport with { Y = 0 };
        }

        _stickToBottom = followsTail;
        _items = segment.Items;
        HashSet<string> present = [.. _items.Select(item => item.Key)];
        _expanded.RemoveWhere(key => !present.Contains(key));
        _known.RemoveWhere(key => !present.Contains(key));
        foreach (PageTimelineItem item in _items)
        {
            if (_known.Add(item.Key) && item.Expanded)
            {
                _expanded.Add(item.Key);
            }
        }

        if (_selectedKey is null || !present.Contains(_selectedKey))
        {
            _selectedKey = _items.Count > 0 ? _items[0].Key : null;
        }

        _dirty = true;
        SetNeedsDraw();
    }

    /// <summary>某一项当前是否展开。</summary>
    /// <param name="key">项的稳定标识。</param>
    public bool IsExpanded(string key) => _expanded.Contains(key);

    /// <summary>某一正文行的文本，供用例按行断言。</summary>
    /// <param name="row">正文行号。</param>
    internal string TextAt(int row)
    {
        BuildRows();

        return row >= 0 && row < _rows.Count ? _rows[row].Text : string.Empty;
    }

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        bool handled;
        if (key == Key.CursorUp)
        {
            handled = MoveSelection(-1);
        }
        else if (key == Key.CursorDown)
        {
            handled = MoveSelection(1);
        }
        else if (key == Key.Enter || key == Key.Space)
        {
            handled = ToggleSelected();
        }
        else if (key == Key.CursorLeft)
        {
            handled = CollapseSelected();
        }
        else if (key == Key.CursorRight)
        {
            handled = ExpandSelected();
        }
        else if (key == Key.PageUp)
        {
            ScrollTo(Viewport.Y - PageRows());
            handled = true;
        }
        else if (key == Key.PageDown)
        {
            ScrollTo(Viewport.Y + PageRows());
            handled = true;
        }
        else if (key == Key.Home)
        {
            ScrollTo(0);
            handled = true;
        }
        else if (key == Key.End)
        {
            BuildRows();
            ScrollTo(_rows.Count);
            handled = true;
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
            ScrollTo(Viewport.Y - WheelRows);
            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollTo(Viewport.Y + WheelRows);
            mouse.Handled = true;

            return true;
        }

        BuildRows();
        if ((mouse.IsSingleClicked || mouse.IsDoubleClicked)
            && mouse.Position is { } position
            && HitRow(position.Y) is { } row)
        {
            TimelineRow line = _rows[row];
            Select(line.Key);
            if (mouse.IsDoubleClicked)
            {
                Toggle(line.Key);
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
        BuildRows();

        int height = Math.Max(0, Viewport.Height);
        if (height == 0)
        {
            return true;
        }

        int max = Math.Max(0, _rows.Count - height);
        if (Viewport.Y > max)
        {
            Viewport = Viewport with { Y = max };
        }

        for (int row = 0; row < height && Viewport.Y + row < _rows.Count; row++)
        {
            TimelineRow line = _rows[Viewport.Y + row];
            if (line.IsHeader && string.Equals(line.Key, _selectedKey, StringComparison.Ordinal))
            {
                SetAttributeForRole(HasFocus ? VisualRole.Focus : VisualRole.Active);
            }
            else
            {
                SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            }

            AddStr(0, row, Pad(line.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <inheritdoc/>
    protected override void OnViewportChanged(DrawEventArgs e)
    {
        base.OnViewportChanged(e);
        if (e.OldViewport.Width != e.NewViewport.Width)
        {
            _dirty = true;
        }

        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override void OnHasFocusChanged(bool newHasFocus, View? previousFocusedView, View? focusedView)
    {
        if (newHasFocus)
        {
            EnsureSelectedVisible();
        }

        SetNeedsDraw();
    }

    private int PageRows() => Math.Max(1, Viewport.Height - 1);

    private int? HitRow(int viewportRow)
    {
        int row = Viewport.Y + viewportRow;

        return row >= 0 && row < _rows.Count ? row : null;
    }

    private bool MoveSelection(int delta)
    {
        if (delta == 0 || _items.Count == 0)
        {
            return false;
        }

        int current = _selectedKey is { } key ? IndexOf(key) : -1;
        int next = current < 0 ? 0 : Math.Clamp(current + delta, 0, _items.Count - 1);
        if (next == current)
        {
            return false;
        }

        Select(_items[next].Key);

        return true;
    }

    private int IndexOf(string key)
    {
        for (int index = 0; index < _items.Count; index++)
        {
            if (string.Equals(_items[index].Key, key, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private void Select(string key)
    {
        if (string.Equals(_selectedKey, key, StringComparison.Ordinal))
        {
            return;
        }

        _stickToBottom = false;
        _selectedKey = key;
        EnsureSelectedVisible();
        SetNeedsDraw();
    }

    private void EnsureSelectedVisible()
    {
        BuildRows();
        if (_selectedKey is { } key && _headerRows.TryGetValue(key, out int row))
        {
            EnsureRowVisible(row);
        }
    }

    private void EnsureRowVisible(int row)
    {
        int height = Math.Max(1, Viewport.Height);
        if (row < Viewport.Y)
        {
            ScrollTo(row);
        }
        else if (row >= Viewport.Y + height)
        {
            ScrollTo(row - height + 1);
        }
    }

    private bool ToggleSelected() => Toggle(_selectedKey);

    private bool Toggle(string? key)
    {
        if (key is null || IndexOf(key) < 0)
        {
            return false;
        }

        bool currentlyExpanded = _expanded.Contains(key);
        if (currentlyExpanded)
        {
            _expanded.Remove(key);
        }
        else
        {
            _expanded.Add(key);
        }

        _stickToBottom = false;
        _dirty = true;
        BuildRows();
        if (_headerRows.TryGetValue(key, out int row))
        {
            EnsureRowVisible(row);
            if (!currentlyExpanded)
            {
                EnsureRowVisible(row + 1);
            }
        }

        SetNeedsDraw();

        return true;
    }

    private bool CollapseSelected()
    {
        if (_selectedKey is not { } key || !_expanded.Remove(key))
        {
            return false;
        }

        _stickToBottom = false;
        _dirty = true;
        BuildRows();
        EnsureSelectedVisible();
        SetNeedsDraw();

        return true;
    }

    private bool ExpandSelected()
    {
        if (_selectedKey is not { } key || !_expanded.Add(key))
        {
            return false;
        }

        _stickToBottom = false;
        _dirty = true;
        BuildRows();
        if (_headerRows.TryGetValue(key, out int row))
        {
            EnsureRowVisible(row + 1);
        }

        SetNeedsDraw();

        return true;
    }

    private void ScrollTo(int offset)
    {
        _stickToBottom = false;
        BuildRows();
        int max = Math.Max(0, _rows.Count - Math.Max(0, Viewport.Height));
        int next = Math.Clamp(offset, 0, max);
        if (next == Viewport.Y)
        {
            return;
        }

        Viewport = Viewport with { Y = next };
        SetNeedsDraw();
    }

    private void BuildRows()
    {
        int width = Math.Max(1, Viewport.Width);
        if (!_dirty && width == _builtWidth)
        {
            return;
        }

        _dirty = false;
        _builtWidth = width;
        List<TimelineRow> rows = [];
        Dictionary<string, int> headers = new(StringComparer.Ordinal);
        foreach (PageTimelineItem item in _items)
        {
            headers[item.Key] = rows.Count;
            bool expanded = _expanded.Contains(item.Key);
            rows.Add(new TimelineRow(
                $"{(expanded ? ExpandedGlyph : CollapsedGlyph)} {item.Header}",
                item.HeaderTone,
                true,
                item.Key));
            if (!expanded)
            {
                continue;
            }

            if (item.Body.Length == 0)
            {
                rows.Add(new TimelineRow(new string(' ', BodyIndent) + "—", item.BodyTone, false, item.Key));
            }
            else
            {
                foreach (string line in RecordText.Lines(item.Body))
                {
                    foreach (string wrapped in TextFormatter.Format(
                        line,
                        Math.Max(1, width - BodyIndent),
                        Alignment.Start,
                        wordWrap: true,
                        multiLine: true))
                    {
                        rows.Add(new TimelineRow(
                            new string(' ', BodyIndent) + wrapped,
                            item.BodyTone,
                            false,
                            item.Key));
                    }
                }
            }

            if (item != _items[^1])
            {
                rows.Add(new TimelineRow(string.Empty, Tone.Normal, false, item.Key));
            }
        }

        _rows = rows;
        _headerRows = headers;
        SetContentHeight(_rows.Count);
        int max = Math.Max(0, _rows.Count - Math.Max(0, Viewport.Height));
        if (_stickToBottom)
        {
            _stickToBottom = false;
            Viewport = Viewport with { Y = max };
        }
        else if (Viewport.Y > max)
        {
            Viewport = Viewport with { Y = max };
        }
    }

    private string Pad(string text)
    {
        int width = Math.Max(0, Viewport.Width);
        int columns = text.GetColumns();

        return columns >= width ? text : text + new string(' ', width - columns);
    }

    private sealed record TimelineRow(string Text, Tone Tone, bool IsHeader, string Key);
}
