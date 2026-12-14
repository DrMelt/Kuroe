using System.Data;
using System.Drawing;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.ViewComponent;

/// <summary>页面内一块区域的托管视图：段按段序纵向排列，段之间留一行间隔，每段按形状交给色调文本、标准表格、
/// 标准树、时间线、表单或条目视图；表单页面的表单排在段之后并保留自身视口。未声明随正文滚动的表格、时间线与表单保留自身视口，
/// 最后一个这样的项取满剩余高度；其余区域由自身承载整体滚动，段按内容行数取高，选择与焦点把目标行带入可见范围。
/// 动作只经条目、表格行与树节点交出，表单只交出提交请求，区域本身不解释动作含义。</summary>
internal sealed class PageRegionHost : View
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    private readonly List<PageBodyHost> _hosts = [];
    private IReadOnlyList<PageSegment> _segments = [];
    private PageForm? _form;
    private int _contentRows;
    private int _offset;
    private bool _scrollable;

    public PageRegionHost()
    {
        // 正文区域的子视图需要可聚焦，父视图的 CanFocus 必须为真；区域自身不参与 Tab 停靠。
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>区域内容的总行数。</summary>
    public int ContentRows => _contentRows;

    /// <summary>区域当前滚动偏移，首行为 0。</summary>
    public int Offset => _offset;

    /// <summary>区域是否由自身承载整体滚动。</summary>
    public bool ScrollsContent => _scrollable;

    /// <summary>段携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>表单请求提交，界面据此读取表单值并交给页面控制器。</summary>
    public event Action? FormSubmitted;

    /// <summary>该区域当前是否有可获得焦点的内容。</summary>
    public bool HasFocusable => PageRegionLayout.HasFocusable(_segments, _form is not null);

    /// <summary>该区域的表单，没有时为空。</summary>
    public PageForm? Form => _form;

    /// <summary>该区域表单的可编辑字段当前取值，没有表单时为空。</summary>
    public IReadOnlyList<string>? FormValues
    {
        get
        {
            if (_form is null)
            {
                return null;
            }

            return _hosts.Count > _segments.Count ? _hosts[^1].FormValues : null;
        }
    }

    /// <summary>换一区的段与表单并按段序重排。刷新同一页时保留滚动位置，进入新页时可回到开头。</summary>
    /// <param name="segments">区域的段序列。</param>
    /// <param name="form">段之后的表单，没有时为空。</param>
    /// <param name="resetScroll">是否回到内容开头。</param>
    public void Show(IReadOnlyList<PageSegment> segments, PageForm? form = null, bool resetScroll = false)
    {
        int previousRows = _contentRows;
        bool followsTail = _scrollable
            && previousRows > 0
            && _offset + Math.Max(0, Viewport.Height) >= previousRows;
        _segments = segments;
        _form = form;
        int count = segments.Count + (form is null ? 0 : 1);
        while (_hosts.Count > count)
        {
            PageBodyHost last = _hosts[^1];
            Remove(last);
            last.Dispose();
            _hosts.RemoveAt(_hosts.Count - 1);
        }

        while (_hosts.Count < count)
        {
            PageBodyHost host = new()
            {
                X = 0,
                Width = Dim.Fill(),
            };
            host.ActionInvoked += action => ActionInvoked?.Invoke(action);
            host.FormSubmitted += () => FormSubmitted?.Invoke();
            host.SelectionMoved += row => EnsureVisible(host.Frame.Y + row);
            host.ScrollRequested += ScrollBy;
            host.RowsChanged += OnHostRowsChanged;
            host.FocusEntered += () => EnsureVisible(host.Frame.Y + (host.SelectedRow ?? 0));
            Add(host);
            _hosts.Add(host);
        }

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(segments, null, form is not null);
        _scrollable = plan.Count > 0 && !plan.Any(slot => slot.Fills);
        for (int index = 0; index < segments.Count; index++)
        {
            _hosts[index].Show(segments[index]);
            _hosts[index].ScrollsParent = _scrollable;
        }

        if (form is not null)
        {
            _hosts[^1].ShowForm(form);
            _hosts[^1].ScrollsParent = _scrollable;
        }

        ApplyLayout();
        if (_scrollable && !resetScroll)
        {
            ScrollTo(followsTail ? _contentRows : _offset);
        }
        else
        {
            _offset = 0;
            Viewport = Viewport with { Y = 0 };
        }

        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>按各项的实际行数重新排列，表单行数变化时也走这一处。</summary>
    private void ApplyLayout()
    {
        if (_hosts.Count != _segments.Count + (_form is null ? 0 : 1))
        {
            return;
        }

        int[] rows = [.. _hosts.Select(host => Math.Max(1, host.ContentRows))];
        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(
            _segments, [.. rows.Take(_segments.Count)], _form is not null);
        for (int index = 0; index < plan.Count; index++)
        {
            PageRegionSlot slot = plan[index];
            _hosts[index].Y = slot.FromBottom ? Pos.AnchorEnd(slot.Rows + slot.Bottom) : slot.Top;
            _hosts[index].Height = slot.Fills ? Dim.Fill(slot.Bottom) : Dim.Absolute(slot.Rows);
        }

        if (_scrollable)
        {
            _contentRows = plan.Count == 0 ? 0 : plan[^1].Top + plan[^1].Rows;
            SetContentHeight(_contentRows);
            ScrollTo(_offset);

            return;
        }

        _offset = 0;
        if (Viewport.Y != 0)
        {
            Viewport = Viewport with { Y = 0 };
        }

        _contentRows = plan.Count == 0 ? 0 : Math.Max(0, Viewport.Height);
        SetContentHeight(_contentRows);
    }

    /// <summary>某项的实际行数变化后重排；表单多行字段增减时触发。</summary>
    private void OnHostRowsChanged()
    {
        ApplyLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>按行滚动区域，滚动范围不越过内容首尾。</summary>
    /// <param name="lines">向下为正的行数。</param>
    public void ScrollBy(int lines) => ScrollTo(_offset + lines);

    /// <summary>滚动到指定行，范围不越过内容首尾。</summary>
    /// <param name="offset">目标偏移。</param>
    public void ScrollTo(int offset)
    {
        if (!_scrollable)
        {
            return;
        }

        int max = Math.Max(0, _contentRows - Math.Max(0, Viewport.Height));
        int next = Math.Clamp(offset, 0, max);
        if (next == _offset)
        {
            return;
        }

        _offset = next;
        Viewport = Viewport with { Y = next };
        SetNeedsDraw();
    }

    /// <summary>把一行内容滚动到可见范围，选择移动与焦点切换后调用。</summary>
    /// <param name="row">区域内容坐标里的行号。</param>
    public void EnsureVisible(int row)
    {
        if (!_scrollable)
        {
            return;
        }

        int height = Math.Max(0, Viewport.Height);
        if (height == 0)
        {
            return;
        }

        int top = _offset;
        if (row < top)
        {
            top = row;
        }
        else if (row >= top + height)
        {
            top = row - height + 1;
        }

        ScrollTo(top);
    }

    /// <summary>把焦点交给首个可聚焦块；没有这样的块时交给区域本身，由区域承载整体滚动。</summary>
    public void FocusRegion()
    {
        foreach (PageBodyHost host in _hosts)
        {
            if (host.CanFocusBody)
            {
                host.FocusBody();
                EnsureVisible(host.Frame.Y + (host.SelectedRow ?? 0));

                return;
            }
        }

        SetFocus();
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
            ScrollTo(_contentRows);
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
        if (_scrollable && (mouse.Flags & MouseFlags.WheeledUp) != 0)
        {
            ScrollBy(-WheelRows);
            mouse.Handled = true;

            return true;
        }

        if (_scrollable && (mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollBy(WheelRows);
            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }

    /// <summary>视口高度变化后重新钳制偏移；空区域保持无内容。</summary>
    /// <param name="e">视口变化参数。</param>
    protected override void OnViewportChanged(DrawEventArgs e)
    {
        base.OnViewportChanged(e);
        if (_scrollable)
        {
            ScrollTo(_offset);

            return;
        }

        _offset = 0;
        if (Viewport.Y != 0)
        {
            Viewport = Viewport with { Y = 0 };
        }

        _contentRows = _segments.Count == 0 && _form is null ? 0 : Math.Max(0, Viewport.Height);
        SetContentHeight(_contentRows);
    }

    private int PageRows() => Math.Max(1, Viewport.Height - 1);
}

/// <summary>页面正文的一段或表单：表格段交给标准 TableView，段标题交给文本视图并与表格同时可见，
/// 带动作的树段交给标准树视图，只读树按内容行数随区域滚动；文本段交给按行着色的 ToneLinesView，
/// 时间线段交给自滚动的 ProcessTimelineView，表单交给 FormPane，字段段与条目段交给逐行渲染的 PageBodyView。
/// 随正文滚动时页码键与滚轮交给所在区域，保留自身视口时由控件自身滚动。</summary>
internal sealed class PageBodyHost : View
{
    private readonly PageBodyView _entries;
    private readonly ToneLinesView _text;
    private readonly ToneLinesView _sectionTitle;
    private readonly PageTableView _table;
    private readonly PageTreeView _tree;
    private readonly ProcessTimelineView _timeline;
    private readonly Dictionary<(Tone Tone, bool Selectable), Scheme> _rowSchemes = [];
    private IReadOnlyList<PageTableRow> _tableRows = [];
    private IReadOnlyList<int> _tableDesiredWidths = [];
    private IReadOnlyList<int> _appliedTableWidths = [];
    private DataTable? _data;
    private FormPane? _form;
    private string? _formKey;
    private View _current;
    private bool _restoringTable;
    private bool _restoringTree;
    private bool _scrollsParent = true;
    private bool _tableTitleShown;
    private bool _treeTitleShown;
    private int _treeRows;

    public PageBodyHost()
    {
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        _entries = new PageBodyView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _entries.ActionInvoked += action => ActionInvoked?.Invoke(action);
        _entries.SelectionMoved += row => SelectionMoved?.Invoke(row);
        _entries.ScrollRequested += lines => ScrollRequested?.Invoke(lines);
        _entries.HasFocusChanged += (_, e) =>
        {
            if (e.NewValue)
            {
                FocusEntered?.Invoke();
            }
        };
        _text = new ToneLinesView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            Visible = false,
        };
        _text.ScrollRequested += lines => ScrollRequested?.Invoke(lines);
        _text.HasFocusChanged += (_, e) =>
        {
            if (e.NewValue)
            {
                FocusEntered?.Invoke();
            }
        };
        _sectionTitle = new ToneLinesView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
            Visible = false,
        };
        _sectionTitle.ScrollRequested += lines => ScrollRequested?.Invoke(lines);
        _table = new PageTableView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            FullRowSelect = true,
            Visible = false,
            ScrollsParent = true,
        };
        _table.ScrollRequested += lines => ScrollRequested?.Invoke(lines);
        // Enter 与双击在界面库里同属接受动作，行与节点因而只在这一条路径上交出动作，不重复触发。
        _table.Accepted += (_, _) =>
            Activate(PageSelectedAction.OfTableRow(_tableRows, _table.Value?.SelectedCell.Y));
        _table.ValueChanged += (_, _) => OnTableSelectionChanged();
        _table.HasFocusChanged += (_, e) =>
        {
            if (e.NewValue)
            {
                FocusEntered?.Invoke();
            }
        };
        _tree = new PageTreeView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            Visible = false,
            ScrollsParent = true,
            ColorGetter = TreeScheme
        };
        _tree.ScrollRequested += lines => ScrollRequested?.Invoke(lines);
        _tree.SelectionChanged += (_, _) => OnTreeSelectionChanged();
        _tree.Accepted += (_, _) => Activate(PageSelectedAction.OfTreeNode(SelectedPageNode()));
        _tree.HasFocusChanged += (_, e) =>
        {
            if (e.NewValue)
            {
                FocusEntered?.Invoke();
            }
        };
        _timeline = new ProcessTimelineView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            Visible = false,
        };
        _timeline.HasFocusChanged += (_, e) =>
        {
            if (e.NewValue)
            {
                FocusEntered?.Invoke();
            }
        };
        _current = _entries;
        Add(_entries, _sectionTitle, _text, _table, _tree, _timeline);
    }

    /// <summary>段携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>表单请求提交，界面据此读取表单值并交给页面控制器。</summary>
    public event Action? FormSubmitted;

    /// <summary>当前选中行变化，行号是段内内容行号。</summary>
    public event Action<int>? SelectionMoved;

    /// <summary>段内视图请求滚动区域，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <summary>焦点进入段内视图，区域据此把该段带入可见范围。</summary>
    public event Action? FocusEntered;

    /// <summary>该块的实际行数变化，区域据此重新排列；表单多行字段增减时触发。</summary>
    public event Action? RowsChanged;

    /// <summary>当前承载内容的视图。</summary>
    public View CurrentView => _current;

    /// <summary>当前承载内容的视图是否可以获得焦点。</summary>
    public bool CanFocusBody => _current.CanFocus;

    /// <summary>当前块占用的内容行数，按实际承载视图给出。</summary>
    public int ContentRows => _current switch
    {
        PageBodyView entries => entries.ContentRows,
        ToneLinesView text => text.ContentRows,
        PageTableView => _tableRows.Count + PageTable.HeaderRows + (_tableTitleShown ? 1 : 0),
        PageTreeView => _treeRows,
        ProcessTimelineView => Math.Max(1, Viewport.Height),
        FormPane form => form.ContentRows,
        _ => Math.Max(1, _current.Frame.Height),
    };

    /// <summary>表格列宽随可见宽度分配：按表头与单元格的期望宽度收缩，避免总宽超出视口。</summary>
    private void ApplyTableWidths()
    {
        if (_tableDesiredWidths is not { Count: > 0 } desired)
        {
            return;
        }

        int available = _table.Viewport.Width;
        if (available <= 0)
        {
            available = Viewport.Width;
        }

        if (available <= 0)
        {
            return;
        }

        IReadOnlyList<int> widths = PageTableWidths.Fit(desired, available);
        if (widths.SequenceEqual(_appliedTableWidths))
        {
            return;
        }

        _appliedTableWidths = [.. widths];
        for (int index = 0; index < widths.Count; index++)
        {
            _table.Style.GetOrCreateColumnStyle(index).MaxWidth = widths[index];
        }

        _table.SetNeedsLayout();
        _table.SetNeedsDraw();
    }

    /// <summary>当前选中行在块内的内容行号，当前块不是条目视图、表格或树时为空。</summary>
    public int? SelectedRow
    {
        get
        {
            if (ReferenceEquals(_current, _entries))
            {
                return _entries.SelectedContentRow;
            }

            if (ReferenceEquals(_current, _table))
            {
                return TableSelectedRow();
            }

            if (ReferenceEquals(_current, _tree))
            {
                return TreeSelectedRow();
            }

            return ReferenceEquals(_current, _timeline) ? _timeline.SelectedRow : null;
        }
    }

    /// <summary>表格第几行的色调方案：带动作的行按行色调取用，只读行取用选中不变外观的方案，
    /// 没有色调的可操作行沿用默认方案，越界时为空。</summary>
    /// <param name="rowIndex">表格数据行号。</param>
    internal Scheme? RowSchemeOf(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _tableRows.Count)
        {
            return null;
        }

        PageTableRow row = _tableRows[rowIndex];
        bool selectable = row.Action is not null;
        Tone tone = row.Tone ?? Tone.Normal;
        if (selectable && tone == Tone.Normal)
        {
            return null;
        }

        (Tone Tone, bool Selectable) key = (tone, selectable);
        if (!_rowSchemes.TryGetValue(key, out Scheme? scheme))
        {
            scheme = selectable
                ? ToneAdapter.TableScheme(tone, _table.GetScheme())
                : ToneAdapter.ReadOnlyTableScheme(tone, _table.GetScheme());
            _rowSchemes[key] = scheme;
        }

        return scheme;
    }

    /// <summary>表格与树是否把滚轮交给所在区域；区域整体滚动时开启，否则由控件自身滚动。</summary>
    public bool ScrollsParent
    {
        get => _scrollsParent;
        set
        {
            _scrollsParent = value;
            _table.ScrollsParent = value;
            _tree.ScrollsParent = value;
        }
    }

    /// <summary>当前表单的可编辑字段取值，当前块不是表单时为空。</summary>
    public IReadOnlyList<string>? FormValues =>
        ReferenceEquals(_current, _form) && _form is not null ? _form.Values : null;

    /// <summary>换一段内容，按段的形状选择标准树、标准表格、标准文本、时间线、表单或条目视图。</summary>
    /// <param name="segment">段。</param>
    public void Show(PageSegment segment)
    {
        View next = segment switch
        {
            PageSegment.Text text => ShowText(text),
            PageSegment.Table table => ShowTable(table),
            PageSegment.Tree tree => ShowTree(tree),
            PageSegment.Fields fields => ShowEntries([.. fields.Values.Select(field => field.ToEntry())], fields.Title),
            PageSegment.Entries entries => ShowEntries(entries.Values, entries.Title),
            PageSegment.Timeline timeline => ShowTimeline(timeline),
            _ => _entries,
        };

        Apply(next);
    }

    /// <summary>换一段表单，稳定标识不变时沿用同一份输入。</summary>
    /// <param name="form">页面表单。</param>
    public void ShowForm(PageForm form) => Apply(ShowFormCore(form));

    /// <summary>把焦点交给当前承载内容的视图，表单交给首个可编辑字段。</summary>
    public void FocusBody()
    {
        if (ReferenceEquals(_current, _form) && _form is not null)
        {
            _form.FocusFirst();

            return;
        }

        _current.SetFocus();
    }

    /// <summary>换承载视图后统一可见性与重绘；离开表单即释放表单，重新进入时按新表单重建。</summary>
    /// <param name="next">新的承载视图。</param>
    private void Apply(View next)
    {
        // 离开表单即释放表单，重新进入时按新表单重建，已提交的输入不会带到下一次。
        if (_form is not null && !ReferenceEquals(_form, next))
        {
            Remove(_form);
            _form.Dispose();
            _form = null;
            _formKey = null;
        }

        _entries.Visible = ReferenceEquals(_entries, next);
        _sectionTitle.Visible = ReferenceEquals(_table, next) && _tableTitleShown
            || ReferenceEquals(_tree, next) && _treeTitleShown;
        _text.Visible = ReferenceEquals(_text, next);
        _table.Visible = ReferenceEquals(_table, next);
        _tree.Visible = ReferenceEquals(_tree, next);
        _timeline.Visible = ReferenceEquals(_timeline, next);
        _form?.Visible = ReferenceEquals(_form, next);

        _current = next;
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>把当前选择的动作交给页面控制器，只读项没有动作时什么也不交出。</summary>
    /// <param name="action">当前选择的动作，没有时为空。</param>
    private void Activate(PageRowAction? action)
    {
        if (action is { } selected)
        {
            ActionInvoked?.Invoke(selected);
        }
    }

    /// <summary>表格当前选择在块内的内容行号，包含段标题行与表头行，没有选择时为空。</summary>
    private int? TableSelectedRow()
    {
        if (_table.Value is not { } selection)
        {
            return null;
        }

        return Math.Max(0, selection.SelectedCell.Y) + PageTable.HeaderRows + (_tableTitleShown ? 1 : 0);
    }

    /// <summary>表格选择移动后把内容行交给所在区域，重建时压住事件。</summary>
    private void OnTableSelectionChanged()
    {
        if (_restoringTable || !ReferenceEquals(_current, _table) || TableSelectedRow() is not { } row)
        {
            return;
        }

        SelectionMoved?.Invoke(row);
    }

    /// <summary>树当前选择在块内的内容行号，没有选择时为空。</summary>
    private int? TreeSelectedRow()
    {
        if (_tree.SelectedObject is not { } selected)
        {
            return null;
        }

        int row = _tree.GetScrollOffsetOf(selected);
        int titleRows = _treeTitleShown ? 1 : 0;

        return row >= 0 ? row + titleRows : null;
    }

    /// <summary>树选择移动后把内容行交给所在区域，重建时压住事件。</summary>
    private void OnTreeSelectionChanged()
    {
        if (_restoringTree || !ReferenceEquals(_current, _tree) || TreeSelectedRow() is not { } row)
        {
            return;
        }

        SelectionMoved?.Invoke(row);
    }

    /// <summary>树视图的当前节点对应的页树节点，没有当前节点时为空。</summary>
    private PageTreeNode? SelectedPageNode() =>
        _tree.SelectedObject is { Tag: PageTreeNode node } ? node : null;

    /// <summary>把树节点装进标准树视图并展开全部层级，带动作的树按节点路径复原选择。
    /// 只读树不可聚焦、不恢复选中，鼠标与滚轮交给所在区域。</summary>
    private PageTreeView ShowTree(PageSegment.Tree segment)
    {
        bool actionable = segment.Actions.Any();
        _tree.CanFocus = actionable;
        _tree.ReadOnly = !actionable;
        if (actionable)
        {
            _tree.MouseBindings.ReplaceCommands(MouseFlags.LeftButtonClicked, Command.Activate);
            _tree.MouseBindings.ReplaceCommands(MouseFlags.LeftButtonDoubleClicked, Command.Accept);
        }
        else
        {
            _tree.MouseBindings.Remove(MouseFlags.LeftButtonClicked);
            _tree.MouseBindings.Remove(MouseFlags.LeftButtonDoubleClicked);
        }

        _treeTitleShown = segment.Title is { Length: > 0 };
        if (segment.Title is { Length: > 0 } title)
        {
            _sectionTitle.Show([new PageLine(title, Tone.Section)]);
        }

        _tree.Y = _treeTitleShown ? 1 : 0;
        _tree.Height = Dim.Fill();
        IReadOnlyList<int>? selected = PathOf(_tree.Objects, _tree.SelectedObject);
        _treeRows = segment.RowCount;
        _restoringTree = true;

        try
        {
            _tree.ClearObjects();
            _tree.AddObjects([.. segment.Value.Roots.Select(BuildNode)]);
            _tree.ExpandAll();
            if (actionable)
            {
                RestoreTreeSelection(selected);
            }
        }
        finally
        {
            _restoringTree = false;
        }

        return _tree;
    }

    /// <summary>树节点方案：按节点色调取前景，只读节点的选中与正常外观相同，带动作的节点保留聚焦与选中角色。</summary>
    /// <param name="node">树节点。</param>
    private Scheme? TreeScheme(ITreeNode node)
    {
        if (node is not TreeNode { Tag: PageTreeNode page })
        {
            return _tree.GetScheme();
        }

        Scheme basis = _tree.GetScheme();
        if (page.Action is null)
        {
            return page.Tone == Tone.Normal
                ? ToneAdapter.ReadOnlyTreeScheme(basis)
                : ToneAdapter.ReadOnlyTreeScheme(page.Tone, basis);
        }

        return page.Tone == Tone.Normal
            ? basis
            : ToneAdapter.TreeScheme(page.Tone, basis);
    }

    /// <summary>在当前树的根对象里找出选中节点的路径，没有选中或找不到时为空。</summary>
    private static IReadOnlyList<int>? PathOf(IEnumerable<object>? roots, object? selected)
    {
        if (selected is not TreeNode || roots is null)
        {
            return null;
        }

        List<TreeNode> nodes = [.. roots.OfType<TreeNode>()];
        for (int index = 0; index < nodes.Count; index++)
        {
            if (ReferenceEquals(nodes[index], selected))
            {
                return [index];
            }

            if (PathIn(nodes[index], selected) is { } childPath)
            {
                return [index, .. childPath];
            }
        }

        return null;
    }

    /// <summary>在一个节点的子节点里找出选中节点的路径，找不到时为空。</summary>
    private static IReadOnlyList<int>? PathIn(TreeNode node, object selected)
    {
        List<TreeNode> children = [.. node.Children.OfType<TreeNode>()];
        for (int index = 0; index < children.Count; index++)
        {
            if (ReferenceEquals(children[index], selected))
            {
                return [index];
            }

            if (PathIn(children[index], selected) is { } childPath)
            {
                return [index, .. childPath];
            }
        }

        return null;
    }

    /// <summary>按节点路径复原树的选择，路径在当前树里不存在时保持未选中。</summary>
    private void RestoreTreeSelection(IReadOnlyList<int>? path)
    {
        if (path is null)
        {
            return;
        }

        IEnumerable<object>? nodes = _tree.Objects;
        object? selected = null;
        foreach (int index in path)
        {
            if (nodes is null)
            {
                return;
            }

            List<object> level = [.. nodes];
            if (index < 0 || index >= level.Count)
            {
                return;
            }

            selected = level[index];
            nodes = selected is TreeNode treeNode ? treeNode.Children.Select(child => (object)child) : null;
        }

        if (selected is ITreeNode selectedNode)
        {
            _tree.SelectedObject = selectedNode;
        }
    }

    /// <summary>把页树节点转成界面库节点，页树节点放在 Tag 上供接受动作时取值。</summary>
    private static TreeNode BuildNode(PageTreeNode node) =>
        new()
        {
            Text = node.Text,
            Tag = node,
            Children = [.. node.Children.Select(BuildNode)],
        };

    /// <summary>把表格行装进标准表格视图，段标题画在表头上方，表头沿用页面背景，
    /// 行色调按数据行取用，保留每行的动作供接受动作时取值，重建后按目标标识复原选择。
    /// 只读表格不可聚焦，点击不改变选中外观；滚轮随区域滚动方式交给区域或留给表格。</summary>
    /// <param name="segment">表格段。</param>
    private PageTableView ShowTable(PageSegment.Table segment)
    {
        PageTable table = segment.Value;
        bool actionable = segment.Actions.Any();
        _table.CanFocus = actionable;
        if (actionable)
        {
            _table.MouseBindings.ReplaceCommands(MouseFlags.LeftButtonClicked, Command.Activate);
            _table.MouseBindings.ReplaceCommands(MouseFlags.LeftButtonDoubleClicked, Command.Accept);
        }
        else
        {
            _table.MouseBindings.Remove(MouseFlags.LeftButtonClicked);
            _table.MouseBindings.Remove(MouseFlags.LeftButtonDoubleClicked);
        }

        _tableTitleShown = segment.Title is { Length: > 0 };
        if (segment.Title is { Length: > 0 } title)
        {
            _sectionTitle.Show([new PageLine(title, Tone.Section)]);
        }

        _table.Y = _tableTitleShown ? 1 : 0;
        _table.Height = Dim.Fill();
        _table.Style.HeaderScheme = TuiTheme.HeaderScheme(_table.GetScheme());
        int? selectedRow = _table.Value?.SelectedCell.Y;
        string? selectedKey = selectedRow is { } index && index >= 0 && index < _tableRows.Count
            ? _tableRows[index].Action?.Target?.Key
            : null;
        _tableRows = table.Rows;
        _tableDesiredWidths = PageTableWidths.Desired(table.Columns, table.Rows);
        _appliedTableWidths = [];
        _table.Style.RowColorGetter = args => RowSchemeOf(args.RowIndex);
        _data?.Dispose();
        _data = new DataTable();
        foreach (string column in table.Columns)
        {
            _data.Columns.Add(column, typeof(string));
        }

        foreach (IReadOnlyList<string> cells in table.Rows.Select(row => row.Cells))
        {
            object?[] values = [.. table.Columns.Select((_, index) =>
                index < cells.Count ? cells[index] : string.Empty)];
            _data.Rows.Add(values);
        }

        _table.Table = new DataTableSource(_data);
        ApplyTableWidths();
        int restore = selectedKey is null ? -1 : IndexOfTarget(table.Rows, selectedKey);
        if (restore < 0 && table.Rows.Count > 0)
        {
            restore = Math.Clamp(selectedRow ?? 0, 0, table.Rows.Count - 1);
        }

        _restoringTable = true;

        try
        {
            _table.Value = table.Rows.Count == 0 ? null : new TableSelection(new Point(0, restore));
        }
        finally
        {
            _restoringTable = false;
        }

        return _table;
    }

    /// <summary>表格里目标标识对应的行号，找不到时返回 -1。</summary>
    private static int IndexOfTarget(IReadOnlyList<PageTableRow> rows, string key)
    {
        for (int index = 0; index < rows.Count; index++)
        {
            if (string.Equals(rows[index].Action?.Target?.Key, key, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>文本段交按行着色的文本视图，滚动由所在区域整体承担。</summary>
    private ToneLinesView ShowText(PageSegment.Text segment)
    {
        _text.CanFocus = segment.Focusable;
        _text.Show(segment.Title is { Length: > 0 } title
            ? [new PageLine(title, Tone.Section), .. segment.Lines]
            : segment.Lines);

        return _text;
    }

    /// <summary>时间线段交自滚动时间线视图，展开与折叠状态由该视图保存。</summary>
    private ProcessTimelineView ShowTimeline(PageSegment.Timeline segment)
    {
        _timeline.Show(segment);

        return _timeline;
    }

    /// <summary>字段段与条目段交条目视图，只含只读条目的段不可聚焦，由区域承担滚动。
    /// 段的标题作为首行画出。</summary>
    private PageBodyView ShowEntries(IReadOnlyList<PageEntry> entries, string? title = null)
    {
        _entries.Show(entries, title);
        _entries.CanFocus = entries.Any(PageSelection.Selectable);

        return _entries;
    }

    /// <summary>表单交表单区，稳定标识不变时沿用同一份输入。</summary>
    /// <param name="form">页面表单。</param>
    private FormPane ShowFormCore(PageForm form)
    {
        if (_form is not null && string.Equals(_formKey, form.Key, StringComparison.Ordinal))
        {
            return _form;
        }

        if (_form is not null)
        {
            Remove(_form);
            _form.Dispose();
        }

        _formKey = form.Key;
        _form = new FormPane(form)
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _form.SubmitRequested += () => FormSubmitted?.Invoke();
        _form.FocusRowChanged += row => SelectionMoved?.Invoke(row);
        _form.RowsChanged += () => RowsChanged?.Invoke();
        Add(_form);

        return _form;
    }

    /// <inheritdoc/>
    protected override void OnSubViewLayout(LayoutEventArgs args)
    {
        base.OnSubViewLayout(args);
        if (ReferenceEquals(_current, _table))
        {
            ApplyTableWidths();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _data?.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>页面树：带动作的树保留标准树的鼠标与选择行为，只读树把鼠标事件交给所在区域。
/// 只读树的选中色由颜色方案压平，节点文本与层级仍由标准树视图绘制。
/// 随正文滚动时滚轮交给正文，保留自身视口时由树自身滚动。</summary>
internal sealed class PageTreeView : TreeView
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    private bool _scrollsParent;

    /// <summary>是否为只读树。</summary>
    public bool ReadOnly { get; set; }

    /// <summary>滚轮是否交给所在区域，区域整体滚动时为真。随正文滚动时不显示树自身的滚动条。</summary>
    public bool ScrollsParent
    {
        get => _scrollsParent;
        set
        {
            if (_scrollsParent == value)
            {
                return;
            }

            _scrollsParent = value;
            if (value)
            {
                ViewportSettings &= ~ViewportSettingsFlags.HasScrollBars;
            }
            else
            {
                ViewportSettings |= ViewportSettingsFlags.HasScrollBars;
            }
        }
    }

    /// <summary>视图请求滚动所在区域，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse me)
    {
        if (ScrollsParent && (me.Flags & MouseFlags.WheeledUp) != 0)
        {
            ScrollRequested?.Invoke(-WheelRows);
            me.Handled = true;

            return true;
        }

        if (ScrollsParent && (me.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollRequested?.Invoke(WheelRows);
            me.Handled = true;

            return true;
        }

        return !ReadOnly && base.OnMouseEvent(me);
    }
}

/// <summary>页面表格：随正文滚动时滚轮交给正文，保留自身视口时沿用标准表格的滚轮行为。</summary>
internal sealed class PageTableView : TableView
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    /// <summary>滚轮是否交给所在区域，区域整体滚动时为真。</summary>
    public bool ScrollsParent { get; set; }

    /// <summary>视图请求滚动所在区域，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse mouse)
    {
        if (ScrollsParent && (mouse.Flags & MouseFlags.WheeledUp) != 0)
        {
            ScrollRequested?.Invoke(-WheelRows);
            mouse.Handled = true;

            return true;
        }

        if (ScrollsParent && (mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollRequested?.Invoke(WheelRows);
            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }
}