using System.Data;
using System.Drawing;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Ports;

#pragma warning disable CS0618 // 只读长文本仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.Views;

/// <summary>页面内一块区域的托管视图：块按块序纵向排列，每块按信息形态交给标准文本、标准表格、
/// 标准树、表单或可聚焦的条目视图；只有最后一个表格、树、文本或表单块取满剩余高度，其余块按内容行数取高。
/// 动作只经清单条目、表格行与树节点交出，表单只交出提交请求，区域本身不解释动作含义。</summary>
internal sealed class PageRegionHost : View
{
    private readonly List<PageBodyHost> _hosts = [];
    private IReadOnlyList<IPageBlock> _blocks = [];

    public PageRegionHost()
    {
        // 正文区域的子视图需要可聚焦，父视图的 CanFocus 必须为真；区域自身不参与 Tab 停靠。
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
    }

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

    /// <summary>换一区的块序列并按块序重排。</summary>
    /// <param name="blocks">区域的块序列。</param>
    public void Show(IReadOnlyList<IPageBlock> blocks)
    {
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
            Add(host);
            _hosts.Add(host);
        }

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(blocks);
        for (int index = 0; index < plan.Count; index++)
        {
            PageRegionSlot slot = plan[index];
            PageBodyHost host = _hosts[index];
            int rows = Math.Max(1, slot.Block.RowCount);
            host.Show(slot.Block);
            host.Y = slot.FromBottom ? Pos.AnchorEnd(rows + slot.Bottom) : slot.Top;
            host.Height = slot.Fills ? Dim.Fill(slot.Bottom) : Dim.Absolute(rows);
        }

        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>把焦点交给该区域的首个可聚焦块，没有时保持不动。</summary>
    public void FocusRegion()
    {
        foreach (PageBodyHost host in _hosts)
        {
            if (host.CanFocus)
            {
                host.FocusBody();

                return;
            }
        }
    }
}

/// <summary>页面正文的一块：表格块交给标准 TableView，树块交给标准 TreeView，只读文本块交给标准 TextView，
/// 表单块交给 FormPane，字段块与清单条目块交给逐行渲染的 PageBodyView。同一时刻只有一个视图可见。</summary>
internal sealed class PageBodyHost : View
{
    private readonly PageBodyView _entries;
    private readonly TextView _text;
    private readonly TableView _table;
    private readonly TreeView _tree;
    private IReadOnlyList<PageTableRow> _tableRows = [];
    private DataTable? _data;
    private FormPane? _form;
    private string? _formKey;
    private View _current;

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
        _text = new TextView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            ReadOnly = true,
            Visible = false,
        };
        _text.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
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
        _tree = new TreeView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            Visible = false,
        };
        _tree.Accepted += (_, _) => Activate(PageSelectedAction.OfTreeNode(SelectedPageNode()));
        _current = _entries;
        Add(_entries, _text, _table, _tree);
    }

    /// <summary>块携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>表单请求提交，界面据此读取表单值并交给页面控制器。</summary>
    public event Action? FormSubmitted;

    /// <summary>当前承载内容的视图。</summary>
    public View CurrentView => _current;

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
            PageTableBlock table => ShowTable(table.Table),
            PageTreeBlock tree => ShowTree(tree.Tree),
            PageFormBlock form => ShowForm(form),
            PageFieldBlock fields => ShowEntries(fields.Entries()),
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
        _text.Visible = ReferenceEquals(_text, next);
        _table.Visible = ReferenceEquals(_table, next);
        _tree.Visible = ReferenceEquals(_tree, next);
        if (_form is not null)
        {
            _form.Visible = ReferenceEquals(_form, next);
        }

        _current = next;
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

    /// <summary>树视图的当前节点对应的页树节点，没有当前节点时为空。</summary>
    private PageTreeNode? SelectedPageNode() =>
        _tree.SelectedObject is { Tag: PageTreeNode node } ? node : null;

    /// <summary>把树节点装进标准树视图并展开全部层级。</summary>
    private TreeView ShowTree(PageTree tree)
    {
        _tree.ClearObjects();
        _tree.AddObjects([.. tree.Roots.Select(BuildNode)]);
        _tree.ExpandAll();

        return _tree;
    }

    /// <summary>把页树节点转成界面库节点，页树节点放在 Tag 上供接受动作时取值。</summary>
    private static TreeNode BuildNode(PageTreeNode node) =>
        new()
        {
            Text = node.Text,
            Tag = node,
            Children = [.. node.Children.Select(BuildNode)],
        };

    /// <summary>把表格行装进标准表格视图，保留每行的动作供接受动作时取值。</summary>
    private TableView ShowTable(PageTable table)
    {
        _tableRows = table.Rows;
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
        _table.Value = new TableSelection(new Point(0, 0));

        return _table;
    }

    /// <summary>只读文本块交标准文本视图，有区块标题时标题先行。</summary>
    private TextView ShowText(PageTextBlock block)
    {
        _text.Text = block.Content;

        return _text;
    }

    /// <summary>字段块与清单条目块交可聚焦的条目视图，条目块的区块标题作为首行画出。</summary>
    private PageBodyView ShowEntries(IReadOnlyList<PageEntry> entries, string? title = null)
    {
        _entries.Show(entries, title);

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
