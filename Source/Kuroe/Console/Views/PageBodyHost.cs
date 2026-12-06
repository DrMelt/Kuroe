using System.Data;
using System.Drawing;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Console.Views;

/// <summary>页面内一块区域的托管视图：块按块序纵向排列，块之间留一行间隔，每块按信息形态交给色调文本、标准表格、
/// 标准树、表单或可聚焦的条目视图。表格、可操作的树与表单保留自己的视口，最后一个这样的块取满剩余高度；
/// 其余区域的块按内容行数取高，由区域整体上下滚动。动作只经清单条目、表格行与树节点交出，
/// 表单只交出提交请求，区域本身不解释动作含义。</summary>
internal sealed class PageRegionHost : View
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    private readonly List<PageBodyHost> _hosts = [];
    private IReadOnlyList<IPageBlock> _blocks = [];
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

    /// <summary>块携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>表单请求提交，界面据此读取表单值并交给页面控制器。</summary>
    public event Action? FormSubmitted;

    /// <summary>该区域当前是否有可操作的条目、表格行或树节点。</summary>
    public bool HasActionable => PageRegionLayout.HasActionable(_blocks);

    /// <summary>该区域当前是否有可聚焦的条目视图或表单。</summary>
    public bool HasEntries => PageRegionLayout.HasEntries(_blocks);

    /// <summary>该区域的表单块，没有时为空。</summary>
    public PageFormBlock? Form => _blocks.OfType<PageFormBlock>().FirstOrDefault();

    /// <summary>该区域表单的可编辑字段当前取值，没有表单时为空。</summary>
    public IReadOnlyList<string>? FormValues
    {
        get
        {
            for (int index = 0; index < _blocks.Count; index++)
            {
                if (_blocks[index] is PageFormBlock)
                {
                    return _hosts[index].FormValues;
                }
            }

            return null;
        }
    }

    /// <summary>换一区的块序列并按块序重排。刷新同一页时保留滚动位置，进入新页时可回到开头。</summary>
    /// <param name="blocks">区域的块序列。</param>
    /// <param name="resetScroll">是否回到内容开头。</param>
    public void Show(IReadOnlyList<IPageBlock> blocks, bool resetScroll = false)
    {
        int previousRows = _contentRows;
        bool followsTail = _scrollable
            && previousRows > 0
            && _offset + Math.Max(0, Viewport.Height) >= previousRows;
        _blocks = blocks;
        while (_hosts.Count > blocks.Count)
        {
            PageBodyHost last = _hosts[^1];
            Remove(last);
            last.Dispose();
            _hosts.RemoveAt(_hosts.Count - 1);
        }

        while (_hosts.Count < blocks.Count)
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
            host.FocusEntered += () => EnsureVisible(host.Frame.Y + (host.SelectedRow ?? 0));
            Add(host);
            _hosts.Add(host);
        }

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(blocks);
        _scrollable = plan.Count > 0 && !plan.Any(slot => slot.Fills);
        for (int index = 0; index < plan.Count; index++)
        {
            PageRegionSlot slot = plan[index];
            PageBodyHost host = _hosts[index];
            int rows = Math.Max(1, slot.Block.RowCount);
            host.Show(slot.Block);
            host.ScrollsParent = _scrollable;
            host.Y = slot.FromBottom ? Pos.AnchorEnd(rows + slot.Bottom) : slot.Top;
            host.Height = _scrollable || !slot.Fills ? Dim.Absolute(rows) : Dim.Fill(slot.Bottom);
        }

        _contentRows = _scrollable
            ? plan[^1].Top + Math.Max(1, plan[^1].Block.RowCount)
            : Math.Max(0, Viewport.Height);
        SetContentHeight(_contentRows);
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

    /// <summary>视口高度变化后重新钳制偏移；取满高度模式保持内容与视口同高。</summary>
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

        _contentRows = Math.Max(0, Viewport.Height);
        SetContentHeight(_contentRows);
    }

    private int PageRows() => Math.Max(1, Viewport.Height - 1);
}

/// <summary>页面正文的一块：表格块交给标准 TableView，表格分区标题交给文本视图并与表格同时可见，
/// 带动作的树块交给标准树视图，只读树按内容行数随区域滚动；只读文本块交给按行着色的 ToneLinesView，
/// 表单块交给 FormPane，字段块与清单条目块交给逐行渲染的 PageBodyView。滚动与页码键由所在区域整体承担。</summary>
internal sealed class PageBodyHost : View
{
    private readonly PageBodyView _entries;
    private readonly ToneLinesView _text;
    private readonly ToneLinesView _tableTitle;
    private readonly TableView _table;
    private readonly PageTreeView _tree;
    private readonly Dictionary<(Tone Tone, bool Selectable), Scheme> _rowSchemes = [];
    private IReadOnlyList<PageTableRow> _tableRows = [];
    private DataTable? _data;
    private FormPane? _form;
    private string? _formKey;
    private View _current;
    private bool _restoringTable;
    private bool _tableTitleShown;

    public PageBodyHost()
    {
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        _entries = new PageBodyView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            ScrollsParent = true,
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
        _tableTitle = new ToneLinesView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
            Visible = false,
        };
        _tableTitle.ScrollRequested += lines => ScrollRequested?.Invoke(lines);
        _table = new TableView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            FullRowSelect = true,
            Visible = false,
        };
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
        };
        _tree.ColorGetter = TreeScheme;
        _tree.Accepted += (_, _) => Activate(PageSelectedAction.OfTreeNode(SelectedPageNode()));
        _tree.HasFocusChanged += (_, e) =>
        {
            if (e.NewValue)
            {
                FocusEntered?.Invoke();
            }
        };
        _current = _entries;
        Add(_entries, _tableTitle, _text, _table, _tree);
    }

    /// <summary>块携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>表单请求提交，界面据此读取表单值并交给页面控制器。</summary>
    public event Action? FormSubmitted;

    /// <summary>当前选中行变化，行号是块内内容行号。</summary>
    public event Action<int>? SelectionMoved;

    /// <summary>块内视图请求滚动区域，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <summary>焦点进入块内视图，区域据此把该块带入可见范围。</summary>
    public event Action? FocusEntered;

    /// <summary>当前承载内容的视图。</summary>
    public View CurrentView => _current;

    /// <summary>当前承载内容的视图是否可以获得焦点。</summary>
    public bool CanFocusBody => _current.CanFocus;

    /// <summary>当前选中行在块内的内容行号，当前块不是条目视图或表格时为空。</summary>
    public int? SelectedRow
    {
        get
        {
            if (ReferenceEquals(_current, _entries))
            {
                return _entries.SelectedContentRow;
            }

            return ReferenceEquals(_current, _table) ? TableSelectedRow() : null;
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

    /// <summary>条目视图是否把翻页键交给所在区域；区域整体滚动时开启，否则由条目视图自行滚动。</summary>
    public bool ScrollsParent
    {
        get => _entries.ScrollsParent;
        set => _entries.ScrollsParent = value;
    }

    /// <summary>当前表单的可编辑字段取值，当前块不是表单时为空。</summary>
    public IReadOnlyList<string>? FormValues =>
        ReferenceEquals(_current, _form) && _form is not null ? _form.Values : null;

    /// <summary>换一块内容，按块的信息形态选择标准树、标准表格、标准文本、表单或条目视图。</summary>
    /// <param name="block">块。</param>
    public void Show(IPageBlock block)
    {
        View next = block switch
        {
            PageTextBlock text => ShowText(text),
            PageTableBlock table => ShowTable(table),
            PageTreeBlock tree => ShowTree(tree),
            PageFormBlock form => ShowForm(form),
            PageFieldBlock fields => ShowEntries(fields.Entries(), fields.Title),
            PageEntryBlock entries => ShowEntries(entries.Entries, entries.Title),
            _ => _entries,
        };

        // 离开表单块即释放表单，重新进入时按新表单重建，已提交的输入不会带到下一次。
        if (_form is not null && !ReferenceEquals(_form, next))
        {
            Remove(_form);
            _form.Dispose();
            _form = null;
            _formKey = null;
        }

        _entries.Visible = ReferenceEquals(_entries, next);
        _tableTitle.Visible = ReferenceEquals(_table, next) && _tableTitleShown;
        _text.Visible = ReferenceEquals(_text, next);
        _table.Visible = ReferenceEquals(_table, next);
        _tree.Visible = ReferenceEquals(_tree, next);
        _form?.Visible = ReferenceEquals(_form, next);

        _current = next;
        SetNeedsLayout();
        SetNeedsDraw();
    }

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

    /// <summary>把当前选择的动作交给页面控制器，只读项没有动作时什么也不交出。</summary>
    /// <param name="action">当前选择的动作，没有时为空。</param>
    private void Activate(PageRowAction? action)
    {
        if (action is { } selected)
        {
            ActionInvoked?.Invoke(selected);
        }
    }

    /// <summary>表格当前选择在块内的内容行号，包含分区标题行与表头行，没有选择时为空。</summary>
    private int? TableSelectedRow()
    {
        if (_table.Value is not { } selection)
        {
            return null;
        }

        return Math.Max(0, selection.SelectedCell.Y) + 1 + (_tableTitleShown ? 1 : 0);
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

    /// <summary>树视图的当前节点对应的页树节点，没有当前节点时为空。</summary>
    private PageTreeNode? SelectedPageNode() =>
        _tree.SelectedObject is { Tag: PageTreeNode node } ? node : null;

    /// <summary>把树节点装进标准树视图并展开全部层级，带动作的树按节点路径复原选择。
    /// 只读树不可聚焦、不恢复选中，鼠标与滚轮交给所在区域。</summary>
    private PageTreeView ShowTree(PageTreeBlock block)
    {
        bool actionable = block.Actions.Any();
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

        IReadOnlyList<int>? selected = PathOf(_tree.Objects, _tree.SelectedObject);
        _tree.ClearObjects();
        _tree.AddObjects([.. block.Tree.Roots.Select(BuildNode)]);
        _tree.ExpandAll();
        if (actionable)
        {
            RestoreTreeSelection(selected);
        }

        return _tree;
    }

    /// <summary>树节点方案：只读节点的选中与正常外观相同，带动作的节点沿用树方案。</summary>
    /// <param name="node">树节点。</param>
    private Scheme? TreeScheme(ITreeNode node) =>
        node is TreeNode { Tag: PageTreeNode { Action: null } }
            ? ToneAdapter.ReadOnlyTreeScheme(_tree.GetScheme())
            : _tree.GetScheme();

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

    /// <summary>把表格行装进标准表格视图，分区标题画在表头上方，表头沿用页面背景，
    /// 行色调按数据行取用，保留每行的动作供接受动作时取值，重建后按目标标识复原选择。
    /// 只读表格不可聚焦，点击与随正文滚动时的滚轮交给区域，行选中不改变外观。</summary>
    /// <param name="block">表格块。</param>
    private TableView ShowTable(PageTableBlock block)
    {
        PageTable table = block.Table;
        bool actionable = block.Actions.Any();
        _table.CanFocus = actionable;
        if (actionable)
        {
            _table.MouseBindings.ReplaceCommands(MouseFlags.LeftButtonClicked, Command.Activate);
            _table.MouseBindings.ReplaceCommands(MouseFlags.LeftButtonDoubleClicked, Command.Accept);
            _table.MouseBindings.ReplaceCommands(MouseFlags.WheeledUp, Command.Up);
            _table.MouseBindings.ReplaceCommands(MouseFlags.WheeledDown, Command.Down);
        }
        else
        {
            _table.MouseBindings.Remove(MouseFlags.LeftButtonClicked);
            _table.MouseBindings.Remove(MouseFlags.LeftButtonDoubleClicked);
            if (block.ScrollsWithRegion)
            {
                _table.MouseBindings.Remove(MouseFlags.WheeledUp);
                _table.MouseBindings.Remove(MouseFlags.WheeledDown);
            }
            else
            {
                _table.MouseBindings.ReplaceCommands(MouseFlags.WheeledUp, Command.Up);
                _table.MouseBindings.ReplaceCommands(MouseFlags.WheeledDown, Command.Down);
            }
        }

        _tableTitleShown = block.Title is { Length: > 0 };
        if (block.Title is { Length: > 0 } title)
        {
            _tableTitle.Show([new ContentLine(title, Tone.Section)]);
        }

        _table.Y = _tableTitleShown ? 1 : 0;
        _table.Height = Dim.Fill();
        _table.Style.HeaderScheme = TuiTheme.HeaderScheme(_table.GetScheme());
        int? selectedRow = _table.Value?.SelectedCell.Y;
        string? selectedKey = selectedRow is { } index && index >= 0 && index < _tableRows.Count
            ? _tableRows[index].Action?.Target?.Key
            : null;
        _tableRows = table.Rows;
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

    /// <summary>只读文本块交按行着色的文本视图，滚动由所在区域整体承担。</summary>
    private ToneLinesView ShowText(PageTextBlock block)
    {
        _text.CanFocus = block.Focusable;
        _text.Show(block.Lines);

        return _text;
    }

    /// <summary>字段块与清单条目块交条目视图，只含只读条目的块不可聚焦，由区域承担滚动。
    /// 条目块的区块标题作为首行画出。</summary>
    private PageBodyView ShowEntries(IReadOnlyList<PageEntry> entries, string? title = null)
    {
        _entries.Show(entries, title);
        _entries.CanFocus = entries.Any(PageSelection.Selectable);

        return _entries;
    }

    /// <summary>表单块交表单区，稳定标识不变时沿用同一份输入。</summary>
    /// <param name="block">表单块。</param>
    private FormPane ShowForm(PageFormBlock block)
    {
        if (_form is not null && string.Equals(_formKey, block.Form.Key, StringComparison.Ordinal))
        {
            return _form;
        }

        if (_form is not null)
        {
            Remove(_form);
            _form.Dispose();
        }

        _formKey = block.Form.Key;
        _form = new FormPane(block.Form)
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _form.SubmitRequested += () => FormSubmitted?.Invoke();
        Add(_form);

        return _form;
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

/// <summary>页面树：带动作的树保留标准树的鼠标与滚轮行为，只读树把鼠标事件交给所在区域。
/// 只读树的选中色由颜色方案压平，节点文本与层级仍由标准树视图绘制。</summary>
internal sealed class PageTreeView : TreeView
{
    /// <summary>是否为只读树。</summary>
    public bool ReadOnly { get; set; }

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse me) => !ReadOnly && base.OnMouseEvent(me);
}
