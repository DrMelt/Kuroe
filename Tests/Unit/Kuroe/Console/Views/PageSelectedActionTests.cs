using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>表格行与树节点的动作取值：由当前选择给出，只读项与没有选择时为空，
/// 取值只由页面内容与当前选择决定，界面据此交给页面控制器。</summary>
public sealed class PageSelectedActionTests
{
    [Fact(DisplayName = "表格行有动作时取出该行的动作")]
    public void A_table_row_with_an_action_yields_it()
    {
        PageRowAction action = Open("目标页");
        IReadOnlyList<PageTableRow> rows = [new(["甲"]), new(["乙"], action)];

        Assert.Equal(action, PageSelectedAction.OfTableRow(rows, 1));
    }

    [Fact(DisplayName = "表格行没有动作时取值为空")]
    public void A_read_only_table_row_yields_nothing()
    {
        IReadOnlyList<PageTableRow> rows = [new(["甲"]), new(["乙"], Open("目标页"))];

        Assert.Null(PageSelectedAction.OfTableRow(rows, 0));
    }

    [Fact(DisplayName = "表格没有选择或选择越界时取值为空")]
    public void A_table_without_a_selection_yields_nothing()
    {
        IReadOnlyList<PageTableRow> rows = [new(["甲"], Open("目标页"))];

        Assert.Null(PageSelectedAction.OfTableRow(rows, null));
        Assert.Null(PageSelectedAction.OfTableRow(rows, -1));
        Assert.Null(PageSelectedAction.OfTableRow(rows, 1));
        Assert.Null(PageSelectedAction.OfTableRow([], 0));
    }

    [Fact(DisplayName = "树节点有动作时取出该节点的动作")]
    public void A_tree_node_with_an_action_yields_it()
    {
        PageRowAction action = Open("目标页");

        Assert.Equal(action, PageSelectedAction.OfTreeNode(new PageTreeNode("节点", [], action)));
    }

    [Fact(DisplayName = "树节点没有动作时取值为空")]
    public void A_read_only_tree_node_yields_nothing()
    {
        Assert.Null(PageSelectedAction.OfTreeNode(new PageTreeNode("节点", [])));
    }

    [Fact(DisplayName = "树没有当前节点时取值为空")]
    public void A_tree_without_a_current_node_yields_nothing() =>
        Assert.Null(PageSelectedAction.OfTreeNode(null));

    private static PageRowAction Open(string name) => PageRowAction.Open(new PageDescriptor(name, name, []));
}