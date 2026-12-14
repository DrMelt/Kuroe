using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>页面表格：列名与逐行单元格，行可以携带打开下级页或执行命令的动作，也可以携带整行色调。
/// 表格的持久内容由页面段给出，渲染由界面库的标准表格视图承担。</summary>
/// <param name="Columns">列名，按显示顺序。</param>
/// <param name="Rows">表格行。</param>
internal sealed record PageTable(IReadOnlyList<string> Columns, IReadOnlyList<PageTableRow> Rows)
{
    /// <summary>标准表格视图的表头占用行数：表头上横线、表头文字与表头下横线。</summary>
    public const int HeaderRows = 3;
}

/// <summary>表格的一行：单元格、可选动作与可选行色调。</summary>
/// <param name="Cells">单元格，顺序与列名一致。</param>
/// <param name="Action">该行的动作，没有时为只读行。</param>
/// <param name="Tone">该行的色调，没有时沿用表格默认色。</param>
internal sealed record PageTableRow(
    IReadOnlyList<string> Cells,
    PageRowAction? Action = null,
    Tone? Tone = null);