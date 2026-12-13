using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>视图选择：由段的形状决定，文本段交按行着色的文本视图，表格段交标准表格视图，
/// 树段交标准树视图，字段段与条目段交可聚焦的条目视图，表单页面的表单交表单视图。表格行与树节点接受一次请求只交出一个动作。</summary>
public sealed class PageBodyHostTests
{
    [Fact(DisplayName = "文本段交按行着色的文本视图")]
    public void Text_segments_go_to_the_text_view()
    {
        PageBodyHost host = new();

        host.Show(new PageSegment.Text([new PageLine("只读", Tone.Normal)]));

        Assert.IsType<ToneLinesView>(host.CurrentView);
    }

    [Fact(DisplayName = "表格段交标准表格视图")]
    public void Table_segments_go_to_the_table_view()
    {
        PageBodyHost host = new();

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])));

        Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
    }

    [Fact(DisplayName = "表格表头聚焦时沿用页面背景")]
    public void The_table_header_uses_the_page_background()
    {
        PageBodyHost host = new();

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])));

        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        Scheme header = Assert.IsType<Scheme>(table.Style.HeaderScheme);
        Assert.Equal(
            table.GetScheme().Normal.Background,
            header.GetAttributeForRole(VisualRole.Focus).Background);
    }

    [Fact(DisplayName = "树段交标准树视图")]
    public void Tree_segments_go_to_the_tree_view()
    {
        PageBodyHost host = new();

        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [])])));

        Assert.IsType<PageTreeView>(host.CurrentView);
    }

    [Fact(DisplayName = "树随正文滚动时不显示自身滚动条")]
    public void A_tree_scrolled_by_the_region_hides_its_own_scrollbars()
    {
        PageTreeView tree = new()
        {
            ScrollsParent = true
        };
        Assert.False(tree.ViewportSettings.HasFlag(ViewportSettingsFlags.HasScrollBars));

        tree.ScrollsParent = false;
        Assert.True(tree.ViewportSettings.HasFlag(ViewportSettingsFlags.HasScrollBars));
    }

    [Fact(DisplayName = "字段段与条目段交条目视图，只有带动作的条目段可聚焦")]
    public void Field_and_entry_segments_go_to_the_entries_view()
    {
        PageBodyHost host = new();

        host.Show(new PageSegment.Fields([new PageField("标签", "取值", Tone.Normal)]));
        PageBodyView fields = Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.False(fields.CanFocus);

        host.Show(new PageSegment.Entries([PageEntry.Plain("甲", Tone.Normal)]));

        Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.False(host.CurrentView.CanFocus);

        host.Show(new PageSegment.Entries(
        [
            PageEntry.Open("甲", Tone.Normal, new PageDescriptor("a", "甲", [])),
        ]));

        Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.True(host.CurrentView.CanFocus);
    }

    [Fact(DisplayName = "表单交表单视图，取值按可编辑字段给出，提交事件冒泡")]
    public void Forms_go_to_the_form_view()
    {
        PageBodyHost host = new();
        int submitted = 0;
        host.FormSubmitted += () => submitted++;
        PageForm form = new(
            "key",
            "标题",
            [new FormField("字段", "初值")],
            PageCommand.SubmitDraft,
            "提示");

        host.ShowForm(form);

        FormPane pane = Assert.IsType<FormPane>(host.CurrentView);
        Assert.Equal(["初值"], host.FormValues ?? []);
        pane.Submit();
        Assert.Equal(1, submitted);

        // 同一标识沿用同一份输入，标识变化即重建
        host.ShowForm(form);
        Assert.Same(pane, host.CurrentView);
        host.ShowForm(form with { Key = "另一份" });
        FormPane other = Assert.IsType<FormPane>(host.CurrentView);
        Assert.NotSame(pane, other);

        // 换到段之后重新进入表单即重建，已填内容不会带到下一次
        host.Show(new PageSegment.Text([new PageLine("其他", Tone.Normal)]));
        host.ShowForm(form);
        Assert.NotSame(other, host.CurrentView);
    }

    [Fact(DisplayName = "表单获得焦点时首个可编辑字段获得焦点")]
    public void Forms_focus_the_first_input()
    {
        PageBodyHost host = new();
        host.ShowForm(new PageForm(
            "key",
            "标题",
            [new FormField("字段")],
            PageCommand.SubmitDraft,
            "提示"));
        host.Layout(new System.Drawing.Size(80, 20));

        host.FocusBody();

        FormPane pane = Assert.IsType<FormPane>(host.CurrentView);
        Assert.NotNull(pane.Focused);
        Assert.NotNull(pane.Focused.Focused);
    }

    [Fact(DisplayName = "页面区域内的表单字段可以获得焦点")]
    public void Form_inside_a_region_takes_focus()
    {
        using PageRegionHost region = new();
        region.Show(
            [],
            new PageForm(
                "key",
                "标题",
                [new FormField("字段")],
                PageCommand.SubmitDraft,
                "提示"));
        region.Layout(new System.Drawing.Size(80, 20));

        region.FocusRegion();

        PageBodyHost host = Assert.IsType<PageBodyHost>(Assert.Single(region.SubViews));
        FormPane pane = Assert.IsType<FormPane>(host.CurrentView);
        Assert.NotNull(pane.Focused);
        Assert.NotNull(pane.Focused.Focused);
    }

    [Fact(DisplayName = "段的内容行数按实际承载视图给出")]
    public void Content_rows_follow_the_current_view()
    {
        PageBodyHost host = new();

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])));
        Assert.Equal(4, host.ContentRows);

        host.Show(new PageSegment.Text([new PageLine("正文", Tone.Normal)]) { Title = "标题" });
        Assert.Equal(2, host.ContentRows);

        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [new PageTreeNode("子", [])])])));
        Assert.Equal(2, host.ContentRows);

        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [new PageTreeNode("子", [])])]))
        {
            Title = "标题",
        });
        Assert.Equal(3, host.ContentRows);

        host.ShowForm(new PageForm(
            "key",
            "标题",
            [new FormField("字段")],
            PageCommand.SubmitDraft,
            "提示"));
        Assert.Equal(4, host.ContentRows);
    }

    [Fact(DisplayName = "表格内容行数计入三行表头")]
    public void Table_content_rows_include_the_header()
    {
        PageBodyHost host = new();
        PageTableRow[] rows = [.. Enumerable.Range(0, 4)
            .Select(index => new PageTableRow([$"值 {index}"]))];

        host.Show(new PageSegment.Table(new PageTable(["列"], rows)));

        Assert.Equal(4 + PageTable.HeaderRows, host.ContentRows);
    }

    [Fact(DisplayName = "表格滚轮随区域滚动方式交给区域或留给表格")]
    public void Table_wheel_follows_the_region_scroll_mode()
    {
        PageBodyHost host = new();
        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        List<int> requested = [];
        host.ScrollRequested += requested.Add;

        host.ScrollsParent = true;
        table.NewMouseEvent(MouseAt(MouseFlags.WheeledDown));
        Assert.Equal([3], requested);

        requested.Clear();
        host.ScrollsParent = false;
        table.NewMouseEvent(MouseAt(MouseFlags.WheeledDown));
        Assert.Empty(requested);
    }

    [Fact(DisplayName = "段按段序逐段换承载视图，视图选择只由段形状决定")]
    public void The_view_follows_the_segment_shape()
    {
        PageBodyHost host = new();
        PageSegment[] segments =
        [
            new PageSegment.Fields([new PageField("标签", "取值", Tone.Normal)]),
            new PageSegment.Entries([PageEntry.Plain("甲", Tone.Normal)]) { Title = "区块" },
            new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])),
            new PageSegment.Tree(new PageTree([new PageTreeNode("根", [])])),
            new PageSegment.Text([new PageLine("只读", Tone.Normal)]),
            new PageSegment.Timeline(
                [new PageTimelineItem("一", "头部", "正文", Tone.Normal, Tone.Normal, Expanded: false)]),
        ];
        Type[] expected =
        [
            typeof(PageBodyView),
            typeof(PageBodyView),
            typeof(PageTableView),
            typeof(PageTreeView),
            typeof(ToneLinesView),
            typeof(ProcessTimelineView),
        ];

        for (int index = 0; index < segments.Length; index++)
        {
            host.Show(segments[index]);
            Assert.Equal(expected[index], host.CurrentView.GetType());
        }
    }

    [Fact(DisplayName = "时间线交自滚动视图，内容行数取视口高度并可以获得焦点")]
    public void Timeline_goes_to_the_timeline_view()
    {
        PageBodyHost host = new() { Width = 40, Height = 10 };
        host.Show(new PageSegment.Timeline(
            [new PageTimelineItem("一", "头部", "正文", Tone.Normal, Tone.Normal, Expanded: false)]));
        host.Layout(new System.Drawing.Size(40, 10));

        ProcessTimelineView timeline = Assert.IsType<ProcessTimelineView>(host.CurrentView);
        Assert.Equal(10, host.ContentRows);
        Assert.True(host.CanFocusBody);

        host.FocusBody();

        Assert.True(timeline.HasFocus);
    }

    [Fact(DisplayName = "表格列宽随可见宽度分配并写入列样式")]
    public void Table_column_widths_follow_the_view_width()
    {
        PageBodyHost host = new() { Width = 40, Height = 10 };
        host.Show(new PageSegment.Table(new PageTable(
            ["列一", "列二"],
            [new PageTableRow([new string('长', 80), "短"])])));
        host.Layout(new System.Drawing.Size(40, 10));

        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        Assert.Equal(2, table.Style.ColumnStyles.Count);
        Assert.True(table.Style.ColumnStyles.Values.Sum(style => style.MaxWidth) + 3 <= 40);
    }

    [Fact(DisplayName = "表格行与树节点用 Enter 或双击交出动作，一次请求只交出一个动作")]
    public void Enter_and_double_click_share_one_path_on_rows_and_nodes()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        List<PageRowAction> activated = [];
        host.ActionInvoked += activated.Add;

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        table.NewKeyDownEvent(Key.Enter);
        Assert.Equal([action], activated);

        activated.Clear();
        table.NewMouseEvent(DoubleClick());
        Assert.Equal([action], activated);

        activated.Clear();
        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [], action)])));
        TreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);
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

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        table.NewKeyDownEvent(Key.Enter);
        table.NewMouseEvent(DoubleClick());

        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [])])));
        TreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);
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

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        table.NewKeyDownEvent(Key.Space);

        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [], action)])));
        TreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);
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

        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        table.NewMouseEvent(Click());
        Assert.Equal(new System.Drawing.Point(0, 0), table.Value?.SelectedCell);

        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [], action)])));
        TreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);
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
        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        table.Value = null;

        table.NewKeyDownEvent(Key.Enter);

        Assert.Empty(activated);
    }

    [Fact(DisplayName = "表格重建后按行目标标识复原选择")]
    public void Table_selection_is_restored_by_target()
    {
        PageTableRow first = Row("甲", "a");
        PageTableRow second = Row("乙", "b");
        PageBodyHost host = new();
        host.Show(new PageSegment.Table(new PageTable(["列"], [first, second])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        table.Value = new TableSelection(new System.Drawing.Point(0, 1));

        host.Show(new PageSegment.Table(new PageTable(["列"], [second, first])));

        Assert.Equal(0, table.Value?.SelectedCell.Y);
    }

    [Fact(DisplayName = "带动作的树重建后按节点路径复原选择")]
    public void Tree_selection_is_restored_by_path()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageSegment.Tree segment = new(new PageTree(
            [new PageTreeNode("甲", [new PageTreeNode("甲一", [], action)], action)]));
        PageBodyHost host = new();
        host.Show(segment);
        TreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);
        TreeNode root = Assert.IsType<TreeNode>(tree.Objects!.First());
        tree.SelectedObject = Assert.Single(root.Children);

        host.Show(segment);

        TreeNode selected = Assert.IsType<TreeNode>(tree.SelectedObject);
        Assert.Equal("甲一", selected.Text);
    }

    [Fact(DisplayName = "表格分区标题画在表头上方，表格让出标题行")]
    public void A_table_title_sits_above_the_header()
    {
        PageBodyHost host = new() { Width = 40, Height = 10 };
        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])]))
        {
            Title = "执行 1 次",
        });

        host.Layout(new System.Drawing.Size(40, 10));

        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        Assert.Equal(1, table.Frame.Y);
        Assert.Equal(host.Frame.Height - 1, table.Frame.Height);
    }

    [Fact(DisplayName = "表格选中行把标题行与表头行计入内容行号")]
    public void Table_selection_reports_the_content_row()
    {
        PageBodyHost host = new() { Width = 40, Height = 10 };
        host.Show(new PageSegment.Table(new PageTable(
            ["列"],
            [new PageTableRow(["甲"]), new PageTableRow(["乙"])]))
        {
            Title = "分区",
        });
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);
        List<int> moved = [];
        host.SelectionMoved += moved.Add;

        table.Value = new TableSelection(new System.Drawing.Point(0, 1));

        Assert.Equal(5, host.SelectedRow);
        Assert.Equal([5], moved);
    }

    [Fact(DisplayName = "表格行按携带的色调取行方案，只读行的选中外观与正常相同")]
    public void Table_rows_take_their_tone()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        host.Show(new PageSegment.Table(new PageTable(
            ["列"],
            [
                new PageTableRow(["甲"], action, Tone.Warning),
                new PageTableRow(["乙"], Tone: Tone.Warning),
            ])));

        Scheme? actionable = host.RowSchemeOf(0);

        Assert.NotNull(actionable);
        Assert.Equal(
            ToneAdapter.Foreground(Tone.Warning),
            actionable.GetAttributeForRole(VisualRole.Normal).Foreground);
        Assert.NotEqual(actionable.Normal, actionable.Focus);

        Scheme? readOnly = host.RowSchemeOf(1);

        Assert.NotNull(readOnly);
        Assert.Equal(
            ToneAdapter.Foreground(Tone.Warning),
            readOnly.GetAttributeForRole(VisualRole.Normal).Foreground);
        Assert.Equal(readOnly.Normal, readOnly.Focus);
        Assert.Equal(readOnly.Normal, readOnly.Active);
    }

    [Fact(DisplayName = "只读表格段不可聚焦，选中不改变行外观")]
    public void A_read_only_table_cannot_take_focus()
    {
        PageBodyHost host = new();
        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"])])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);

        Assert.False(table.CanFocus);
        Assert.DoesNotContain(Command.Activate, table.MouseBindings.GetCommands(MouseFlags.LeftButtonClicked));
        Scheme scheme = Assert.IsType<Scheme>(host.RowSchemeOf(0));
        Assert.Equal(scheme.Normal, scheme.Focus);
        Assert.Equal(scheme.Normal, scheme.Active);
    }

    [Fact(DisplayName = "带动作的表格段可以聚焦，行选中沿用默认外观")]
    public void An_actionable_table_can_take_focus()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        host.Show(new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"], action)])));
        TableView table = Assert.IsType<TableView>(host.CurrentView, exactMatch: false);

        Assert.True(table.CanFocus);
        Assert.Contains(Command.Activate, table.MouseBindings.GetCommands(MouseFlags.LeftButtonClicked));
        Assert.Null(host.RowSchemeOf(0));
    }

    [Fact(DisplayName = "只读树不可聚焦，节点选中不改变外观")]
    public void A_read_only_tree_cannot_take_focus()
    {
        PageBodyHost host = new();
        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [])])));
        PageTreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);

        Assert.False(tree.CanFocus);
        Assert.True(tree.ReadOnly);
        Assert.DoesNotContain(Command.Activate, tree.MouseBindings.GetCommands(MouseFlags.LeftButtonClicked));

        ITreeNode root = Assert.Single(tree.Objects!);
        Scheme scheme = Assert.IsType<Scheme>(tree.ColorGetter!(root));
        Assert.Equal(scheme.Normal, scheme.Focus);
        Assert.Equal(scheme.Normal, scheme.Active);
    }

    [Fact(DisplayName = "带动作的树可以聚焦，节点选中沿用树方案")]
    public void An_actionable_tree_can_take_focus()
    {
        PageRowAction action = PageRowAction.Open(new PageDescriptor("目标", "目标", []));
        PageBodyHost host = new();
        host.Show(new PageSegment.Tree(new PageTree([new PageTreeNode("根", [], action)])));
        PageTreeView tree = Assert.IsType<PageTreeView>(host.CurrentView);

        Assert.True(tree.CanFocus);
        Assert.False(tree.ReadOnly);
        Assert.Contains(Command.Activate, tree.MouseBindings.GetCommands(MouseFlags.LeftButtonClicked));

        ITreeNode root = Assert.Single(tree.Objects!);
        Scheme scheme = Assert.IsType<Scheme>(tree.ColorGetter!(root));
        Assert.Equal(tree.GetScheme().Normal, scheme.Normal);
    }

    private static PageTableRow Row(string text, string key) =>
        new([text], PageRowAction.Open(new PageDescriptor(key, text, [])));

    private static Mouse DoubleClick() => MouseAt(MouseFlags.LeftButtonDoubleClicked);

    private static Mouse Click() => MouseAt(MouseFlags.LeftButtonClicked);

    private static Mouse MouseAt(MouseFlags flags) =>
        new()
        {
            Flags = flags,
            Position = new System.Drawing.Point(0, 0),
        };
}