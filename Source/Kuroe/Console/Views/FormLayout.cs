using Kuroe.Console.Input;

namespace Kuroe.Console.Views;

/// <summary>表单中一个字段的落位：标签行、输入起始行与输入行数。行号以表单内容区首行为零。</summary>
/// <param name="LabelRow">标签行。</param>
/// <param name="InputRow">输入起始行。</param>
/// <param name="InputRows">输入占用的行数。</param>
internal sealed record FormFieldSlot(int LabelRow, int InputRow, int InputRows);

/// <summary>表单的排布结果：逐字段落位与内容总行数。</summary>
/// <param name="Slots">逐字段落位，按字段声明顺序。</param>
/// <param name="Rows">内容总行数。</param>
internal sealed record FormLayoutPlan(IReadOnlyList<FormFieldSlot> Slots, int Rows);

/// <summary>表单的多字段排布：每个可编辑字段占一行标签与至少一行输入，只读项占一行；剩余高度在可多行字段间平均分配。
/// 可用高度足够时全部项同时可见；不足时按最小行数排布并由承载区滚动。
/// 排布与滚动范围是纯函数，视图只在布局期取用结果。</summary>
internal static class FormLayout
{
    /// <summary>每个字段的标签行数。</summary>
    public const int LabelRows = 1;

    /// <summary>每个字段输入占用的最小行数。</summary>
    public const int MinimumInputRows = 1;

    /// <summary>按声明顺序给出落位与内容总行数。</summary>
    /// <param name="items">表单项。</param>
    /// <param name="availableRows">承载区的可见行数。</param>
    public static FormLayoutPlan Plan(IReadOnlyList<FormItem> items, int availableRows)
    {
        int minimumRows = items.Sum(item => item is FormField ? LabelRows + MinimumInputRows : 1);
        int contentRows = Math.Max(minimumRows, availableRows);
        int extraRows = Math.Max(0, contentRows - minimumRows);
        int multilineCount = items.Count(item => item is FormField { Multiline: true });
        int sharedRows = multilineCount == 0 ? 0 : extraRows / multilineCount;
        int remainder = multilineCount == 0 ? 0 : extraRows % multilineCount;

        List<FormFieldSlot> slots = [];
        int top = 0;
        foreach (FormItem item in items)
        {
            if (item is not FormField field)
            {
                slots.Add(new FormFieldSlot(LabelRow: top, InputRow: top, InputRows: 1));
                top++;

                continue;
            }

            int labelRow = top++;
            int inputRows = MinimumInputRows;
            if (field.Multiline)
            {
                inputRows += sharedRows;
                if (remainder > 0)
                {
                    inputRows++;
                    remainder--;
                }
            }

            slots.Add(new FormFieldSlot(labelRow, top, inputRows));
            top += inputRows;
        }

        return new FormLayoutPlan(slots, contentRows);
    }

    /// <summary>给出把一段内容带入可见范围的滚动偏移：内容顶部在上方时上移，底部在下方时下移，
    /// 内容高于可见区时对齐顶部，结果不越过内容首尾。</summary>
    /// <param name="current">当前滚动偏移。</param>
    /// <param name="top">内容的起始行。</param>
    /// <param name="rows">内容的行数。</param>
    /// <param name="viewportRows">可见行数。</param>
    /// <param name="contentRows">内容总行数。</param>
    public static int ScrollToShow(int current, int top, int rows, int viewportRows, int contentRows)
    {
        int offset = current;
        if (top < offset)
        {
            offset = top;
        }
        else if (top + rows > offset + viewportRows)
        {
            offset = rows > viewportRows ? top : top + rows - viewportRows;
        }

        int max = Math.Max(0, contentRows - Math.Max(0, viewportRows));

        return Math.Clamp(offset, 0, max);
    }
}