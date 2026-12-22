using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

/// <summary>当前选择的动作取值：表格取选择格所在行，树取当前节点，只读项与没有选择时为空。
/// 取值只由页面内容与当前选择决定，界面把结果交给页面控制器，不自行解释动作含义。</summary>
internal static class PageSelectedAction
{
    /// <summary>表格当前选择所在行的动作，没有选择、越界或该行只读时为空。</summary>
    /// <param name="rows">表格行。</param>
    /// <param name="row">当前选择所在的行号，没有选择时为空。</param>
    public static PageRowAction? OfTableRow(IReadOnlyList<PageTableRow> rows, int? row) =>
        row is { } index && index >= 0 && index < rows.Count ? rows[index].Action : null;

    /// <summary>树当前节点的动作，没有节点或该节点只读时为空。</summary>
    /// <param name="node">当前节点，没有选择时为空。</param>
    public static PageRowAction? OfTreeNode(PageTreeNode? node) => node?.Action;
}
