using System.Data;
using System.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;

#pragma warning disable CS0618 // 只读长文本仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.Views;

/// <summary>页面正文的托管视图：表格页交给标准 TableView，只含普通文本与提示且没有行动作的一页交给标准 TextView，
/// 其余页面交给逐行渲染的 PageBodyView，保留行动作、区块标题与错误色调。三者只有一个可见。</summary>
internal sealed class PageBodyHost : View
{
    private readonly PageBodyView _rows;
    private readonly TextView _text;
    private readonly TableView _table;
    private readonly TreeView _tree;
    private IReadOnlyList<PageTableRow> _tableRows = [];
    private DataTable? _data;

    public PageBodyHost()
    {
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        _rows = new PageBodyView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _rows.RowActivated += row => RowActivated?.Invoke(row);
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
                RowActivated?.Invoke(new PageRow(string.Join(" · ", _tableRows[row].Cells), Tone.Normal, action));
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
                && _tree.SelectedObject is TreeNode { Tag: PageRowAction action } node)
            {
                RowActivated?.Invoke(new PageRow(node.Text, Tone.Normal, action));
                key.Handled = true;
            }
        };
        Add(_rows, _text, _table, _tree);
    }

    /// <summary>当前行动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRow>? RowActivated;

    /// <summary>换一页正文，按内容选择标准树、标准表格、标准文本或逐行视图。</summary>
    /// <param name="rows">正文行。</param>
    /// <param name="table">该页的标准表格，没有时为空。</param>
    /// <param name="tree">该页的标准树，没有时为空。</param>
    public void Show(IReadOnlyList<PageRow> rows, PageTable? table = null, PageTree? tree = null)
    {
        bool treeMode = tree is { Roots.Count: > 0 };
        bool tableMode = !treeMode && table is { Rows.Count: > 0 };
        bool text = !treeMode && !tableMode && UsesText(rows);
        _tree.Visible = treeMode;
        _table.Visible = tableMode;
        _text.Visible = !treeMode && !tableMode && text;
        _rows.Visible = !treeMode && !tableMode && !text;
        if (treeMode)
        {
            ShowTree(tree!);
        }
        else if (tableMode)
        {
            ShowTable(table!);
        }
        else if (text)
        {
            _text.Text = string.Join('\n', rows.Select(row => row.Text));
        }
        else
        {
            _rows.Show(rows);
        }

        SetNeedsDraw();
    }

    /// <summary>把焦点交给当前可见的正文视图。</summary>
    public void FocusBody()
    {
        if (_tree.Visible)
        {
            _tree.SetFocus();
        }
        else if (_table.Visible)
        {
            _table.SetFocus();
        }
        else if (_text.Visible)
        {
            _text.SetFocus();
        }
        else
        {
            _rows.SetFocus();
        }
    }

    /// <summary>把树节点装进标准树视图并展开全部层级。</summary>
    private void ShowTree(PageTree tree)
    {
        _tree.ClearObjects();
        _tree.AddObjects([.. tree.Roots.Select(BuildNode)]);
        _tree.ExpandAll();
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
    private void ShowTable(PageTable table)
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
    }

    /// <summary>只有普通文本与提示、没有行动作的一页走标准文本视图；区块、成功、警告与错误色调保留逐行视图。</summary>
    private static bool UsesText(IReadOnlyList<PageRow> rows) =>
        rows.Count > 0 && rows.All(row =>
            row.Action is null && row.Tone is Tone.Normal or Tone.Hint);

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