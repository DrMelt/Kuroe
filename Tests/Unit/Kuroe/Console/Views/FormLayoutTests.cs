using Kuroe.Console.Input;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>表单排布：每项占一行标题与给定内容行数，内容总行数小于可见高度时保留空白，
/// 大于可见高度时由承载区滚动；多行输入最少三行且没有上限。</summary>
public sealed class FormLayoutTests
{
    [Fact(DisplayName = "按给定内容行数逐项落位，内容总行数取可见高度")]
    public void Items_follow_the_given_content_rows()
    {
        FormField[] fields =
        [
            Multiline("甲"),
            Multiline("乙"),
        ];

        FormLayoutPlan plan = FormLayout.Plan(fields, [5, 5], availableRows: 12);

        Assert.Equal(12, plan.Rows);
        Assert.Equal(
            [
                new FormFieldSlot(LabelRow: 0, ContentRow: 1, ContentRows: 5),
                new FormFieldSlot(LabelRow: 6, ContentRow: 7, ContentRows: 5),
            ],
            plan.Slots);
        Assert.All(plan.Slots, slot => Assert.True(slot.ContentRow + slot.ContentRows <= plan.Rows));
    }

    [Fact(DisplayName = "单行字段与只读项按一行内容排布")]
    public void Singleline_and_read_only_items_take_one_content_row()
    {
        FormItem[] items =
        [
            Singleline("甲"),
            new FormValue("乙", "值", "固定值"),
            Multiline("丙"),
        ];

        FormLayoutPlan plan = FormLayout.Plan(items, [1, 1, 4], availableRows: 20);

        Assert.Equal(
            [
                new FormFieldSlot(LabelRow: 0, ContentRow: 1, ContentRows: 1),
                new FormFieldSlot(LabelRow: 2, ContentRow: 3, ContentRows: 1),
                new FormFieldSlot(LabelRow: 4, ContentRow: 5, ContentRows: 4),
            ],
            plan.Slots);
        Assert.Equal(20, plan.Rows);
    }

    [Fact(DisplayName = "内容高于可见高度时总行数取内容行数，由承载区滚动")]
    public void Content_taller_than_the_viewport_scrolls()
    {
        FormLayoutPlan plan = FormLayout.Plan([Multiline("甲")], [8], availableRows: 4);

        Assert.Equal(9, plan.Rows);
        Assert.Equal([new FormFieldSlot(LabelRow: 0, ContentRow: 1, ContentRows: 8)], plan.Slots);
    }

    [Fact(DisplayName = "多行输入最少一行，行数增加时回到实际行数且没有上限")]
    public void Multiline_rows_follow_the_line_count()
    {
        Assert.Equal(1, FormLayout.MultilineRows(0));
        Assert.Equal(1, FormLayout.MultilineRows(1));
        Assert.Equal(3, FormLayout.MultilineRows(3));
        Assert.Equal(8, FormLayout.MultilineRows(8));
        Assert.Equal(40, FormLayout.MultilineRows(40));
    }

    [Fact(DisplayName = "内容行数少于最小行数时按最小行数排布")]
    public void Content_rows_are_clamped_to_the_minimum()
    {
        FormLayoutPlan plan = FormLayout.Plan([Singleline("甲")], [0], availableRows: 4);

        Assert.Equal([new FormFieldSlot(LabelRow: 0, ContentRow: 1, ContentRows: 1)], plan.Slots);
        Assert.Equal(4, plan.Rows);
    }

    [Fact(DisplayName = "滚动偏移把内容带入可见范围，高于可见区时对齐顶部并收敛到内容首尾")]
    public void The_scroll_offset_brings_content_into_view()
    {
        Assert.Equal(7, FormLayout.ScrollToShow(current: 0, top: 8, rows: 4, viewportRows: 5, contentRows: 20));
        Assert.Equal(0, FormLayout.ScrollToShow(current: 5, top: 0, rows: 2, viewportRows: 5, contentRows: 20));
        Assert.Equal(10, FormLayout.ScrollToShow(current: 0, top: 10, rows: 8, viewportRows: 5, contentRows: 20));
        Assert.Equal(13, FormLayout.ScrollToShow(current: 0, top: 14, rows: 4, viewportRows: 5, contentRows: 20));
        Assert.Equal(0, FormLayout.ScrollToShow(current: 15, top: 0, rows: 2, viewportRows: 5, contentRows: 20));
    }

    [Fact(DisplayName = "没有字段时内容总行数取可见高度，不留落位")]
    public void An_empty_form_has_no_slots()
    {
        FormLayoutPlan plan = FormLayout.Plan([], [], availableRows: 7);

        Assert.Empty(plan.Slots);
        Assert.Equal(7, plan.Rows);
    }

    private static FormField Singleline(string label) => new(label);

    private static FormField Multiline(string label) => new(label, Multiline: true);
}