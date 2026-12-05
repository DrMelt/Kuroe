using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Xunit;

#pragma warning disable CS0618 // 只读长文本仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.Tests.Views;

/// <summary>视图选择：由块组成决定，纯只读文本块交标准文本视图，表格块交标准表格视图，
/// 树块交标准树视图，字段块与清单条目块交可聚焦的条目视图。表格行与树节点接受一次请求只交出一个动作。</summary>
public sealed class PageBodyHostTests
{
    [Fact(DisplayName = "只读文本块交标准文本视图")]
    public void Text_blocks_go_to_the_text_view()
    {
        PageBodyHost host = new();

        host.Show(new PageTextBlock([new ContentLine("只读", Tone.Normal)]));

        Assert.IsType<TextView>(host.CurrentView);
    }

    [Fact(DisplayName = "表格块交标准表格视图")]
    public void Table_blocks_go_to_the_table_view()
    {
        PageBodyHost host = new();

        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])));

        Assert.IsType<TableView>(host.CurrentView);
    }

    [Fact(DisplayName = "树块交标准树视图")]
    public void Tree_blocks_go_to_the_tree_view()
    {
        PageBodyHost host = new();

        host.Show(new PageTreeBlock(new PageTree([new PageTreeNode("根", [])])));

        Assert.IsType<TreeView>(host.CurrentView);
    }

    [Fact(DisplayName = "字段块与清单条目块交可聚焦的条目视图")]
    public void Field_and_entry_blocks_go_to_the_entries_view()
    {
        PageBodyHost host = new();

        host.Show(new PageFieldBlock([new PageField("标签", "取值", Tone.Normal)]));
        PageBodyView fields = Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.True(fields.CanFocus);

        host.Show(new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]));

        Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.True(host.CurrentView.CanFocus);
    }

    [Fact(DisplayName = "块按块序逐块换承载视图，视图选择只由块组成决定")]
    public void The_view_follows_the_block_order()
    {
        PageBodyHost host = new();
        IPageBlock[] blocks =
        [
            new PageFieldBlock([new PageField("标签", "取值", Tone.Normal)]),
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)], "区块"),
            new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])),
            new PageTreeBlock(new PageTree([new PageTreeNode("根", [])])),
            new PageTextBlock([new ContentLine("只读", Tone.Normal)]),
        ];
        Type[] expected =
        [
            typeof(PageBodyView),
            typeof(PageBodyView),
            typeof(TableView),
            typeof(TreeView),
            typeof(TextView),
        ];

        for (int index = 0; index < blocks.Length; index++)
        {
            host.Show(blocks[index]);
            Assert.Equal(expected[index], host.CurrentView.GetType());
        }
    }

    [Fact(DisplayName = "表格行与树节点用 Enter 或双击交出动作，一次请求只交出一个动作")]
    public void Enter_and_double_click_share_one_path_on_rows_and_nodes()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        List<PageRowAction> activated = [];
        host.ActionInvoked += activated.Add;

        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView);
        table.NewKeyDownEvent(Key.Enter);
        Assert.Equal([action], activated);

        activated.Clear();
        table.NewMouseEvent(DoubleClick());
        Assert.Equal([action], activated);

        activated.Clear();
        host.Show(new PageTreeBlock(new PageTree([new PageTreeNode("根", [], action)])));
        TreeView tree = Assert.IsType<TreeView>(host.CurrentView);
        tree.SelectedObject = tree.Objects!.First();
        tree.NewKeyDownEvent(Key.Enter);
        Assert.Equal([action], activated);

        activated.Clear();
        tree.NewMouseEvent(DoubleClick());
        Assert.Equal([action], activated);
    }

    [Fact(DisplayName = "只读表格行与只读树节点按 Enter 或双击都不交出动作")]
    public void Read_only_rows_and_nodes_invoke_nothing()
    {
        PageBodyHost host = new();
        List<PageRowAction> activated = [];
        host.ActionInvoked += activated.Add;

        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])));
        TableView table = Assert.IsType<TableView>(host.CurrentView);
        table.NewKeyDownEvent(Key.Enter);
        table.NewMouseEvent(DoubleClick());

        host.Show(new PageTreeBlock(new PageTree([new PageTreeNode("根", [])])));
        TreeView tree = Assert.IsType<TreeView>(host.CurrentView);
        tree.SelectedObject = tree.Objects!.First();
        tree.NewKeyDownEvent(Key.Enter);
        tree.NewMouseEvent(DoubleClick());

        Assert.Empty(activated);
    }

    [Fact(DisplayName = "空格留给表格扩展选区与树展开勾选，不交出动作")]
    public void Space_keeps_the_native_meaning_of_rows_and_nodes()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        List<PageRowAction> activated = [];
        host.ActionInvoked += activated.Add;

        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView);
        table.NewKeyDownEvent(Key.Space);

        host.Show(new PageTreeBlock(new PageTree([new PageTreeNode("根", [], action)])));
        TreeView tree = Assert.IsType<TreeView>(host.CurrentView);
        tree.SelectedObject = tree.Objects!.First();
        tree.NewKeyDownEvent(Key.Space);

        Assert.Empty(activated);
    }

    [Fact(DisplayName = "单击只选中表格行与树节点，不交出动作")]
    public void A_single_click_only_selects()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        List<PageRowAction> activated = [];
        host.ActionInvoked += activated.Add;

        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView);
        table.NewMouseEvent(Click());
        Assert.Equal(new System.Drawing.Point(0, 0), table.Value?.SelectedCell);

        host.Show(new PageTreeBlock(new PageTree([new PageTreeNode("根", [], action)])));
        TreeView tree = Assert.IsType<TreeView>(host.CurrentView);
        tree.NewMouseEvent(Click());

        Assert.Empty(activated);
    }

    [Fact(DisplayName = "表格没有选择时按 Enter 不交出动作")]
    public void A_table_without_a_selection_invokes_nothing()
    {
        PageBodyHost host = new();
        List<PageRowAction> activated = [];
        host.ActionInvoked += activated.Add;
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView);
        table.Value = null;

        table.NewKeyDownEvent(Key.Enter);

        Assert.Empty(activated);
    }

    private static Mouse DoubleClick() => MouseAt(MouseFlags.LeftButtonDoubleClicked);

    private static Mouse Click() => MouseAt(MouseFlags.LeftButtonClicked);

    private static Mouse MouseAt(MouseFlags flags) =>
        new()
        {
            Flags = flags,
            Position = new System.Drawing.Point(0, 0),
        };
}