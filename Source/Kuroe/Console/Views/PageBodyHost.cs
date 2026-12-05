using System.Data;
using System.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Ports;

#pragma warning disable CS0618 // 只读长文本仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.Views;

/// <summary>页面内一块区域的托管视图：块按块序纵向排列，每块按信息形态交给标准文本、标准表格、
/// 标准树或可聚焦的条目视图；只有最后一个表格、树或文本块取满剩余高度，其余块按内容行数取高。
/// 动作只经清单条目、表格行与树节点交出，区域本身不解释动作含义。</summary>
internal sealed class PageRegionHost : View
{
    private readonly List<PageBodyHost> _hosts = [];
    private IReadOnlyList<IPageBlock> _blocks = [];

    public PageRegionHost()
    {
        CanFocus = false;
        TabStop = TabBehavior.NoStop;
    }

    /// <summary>块携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>该区域当前是否有可操作的条目、表格行或树节点。</summary>
    public bool HasActionable => PageRegionLayout.HasActionable(_blocks);

    /// <summary>该区域当前是否有可聚焦的条目视图。</summary>
    public bool HasEntries => PageRegionLayout.HasEntries(_blocks);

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
            Add(host);
            _hosts.Add(host);
        }

        IReadOnlyList<PageRegionSlot> plan = PageRegionLayout.Plan(blocks);
        for (int index = 0; index < plan.Count; index++)
        {
            PageRegionSlot slot = plan[index];
            PageBodyHost host = _hosts[index];
            host.Show(slot.Block);
            host.Y = slot.Bottom > 0 ? Pos.AnchorEnd(slot.Bottom) : slot.Top;
            host.Height = slot.Fills ? Dim.Fill(slot.Bottom) : Dim.Absolute(Math.Max(1, slot.Block.RowCount));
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
/// 字段块与清单条目块交给逐行渲染的 PageBodyView。同一时刻只有一个视图可见。</summary>
internal sealed class PageBodyHost : View
{
    private readonly PageBodyView _entries;
    private readonly TextView _text;
    private readonly TableView _table;
    private readonly TreeView _tree;
    private IReadOnlyList<PageTableRow> _tableRows = [];
    private DataTable? _data;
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
        _table.KeyDown += (_, key) =>
        {
            if (key != Key.Enter || _table.Value is not { } selection)
            {
                return;
            }

            int row = selection.SelectedCell.Y;
            if (row >= 0 && row < _tableRows.Count && _tableRows[row].Action is { } action)
            {
                ActionInvoked?.Invoke(action);
                key.Handled = true;
            }
        };
        _tree = new TreeView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            Visible = false,
        };
        _tree.KeyDown += (_, key) =>
        {
            if (key == Key.Enter
                && _tree.SelectedObject is TreeNode { Tag: PageRowAction action })
            {
                ActionInvoked?.Invoke(action);
                key.Handled = true;
            }
        };
        _current = _entries;
        Add(_entries, _text, _table, _tree);
    }

    /// <summary>块携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>当前承载内容的视图。</summary>
    public View CurrentView => _current;

    /// <summary>换一块内容，按块的信息形态选择标准树、标准表格、标准文本或条目视图。</summary>
    /// <param name="block">块。</param>
    public void Show(IPageBlock block)
    {
        View next = block switch
        {
            PageTextBlock text => ShowText(text),
            PageTableBlock table => ShowTable(table.Table),
            PageTreeBlock tree => ShowTree(tree.Tree),
            PageFieldBlock fields => ShowEntries(fields.Entries()),
            PageEntryBlock entries => ShowEntries(entries.Entries, entries.Title),
            _ => _entries,
        };

        foreach (View view in (ReadOnlySpan<View>)[_entries, _text, _table, _tree])
        {
            view.Visible = ReferenceEquals(view, next);
        }

        _current = next;
        SetNeedsDraw();
    }

    /// <summary>把焦点交给当前承载内容的视图。</summary>
    public void FocusBody() => _current.SetFocus();

    /// <summary>把树节点装进标准树视图并展开全部层级。</summary>
    private TreeView ShowTree(PageTree tree)
    {
        _tree.ClearObjects();
        _tree.AddObjects([.. tree.Roots.Select(BuildNode)]);
        _tree.ExpandAll();

        return _tree;
    }

    /// <summary>把页树节点转成界面库节点，动作放在 Tag 上供 Enter 激活。</summary>
    private static TreeNode BuildNode(PageTreeNode node) =>
        new()
        {
            Text = node.Text,
            Tag = node.Action,
            Children = [.. node.Children.Select(BuildNode)],
        };

    /// <summary>把表格行装进标准表格视图，保留每行的动作供 Enter 激活。</summary>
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