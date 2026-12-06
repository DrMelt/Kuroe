using Kuroe.Console.Input;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>表单排布：字段按声明顺序逐块落位，剩余高度只分给可多行字段，
/// 可用高度足够时全部字段同时可见，不足时按最小行数排布并由承载区滚动。</summary>
public sealed class FormLayoutTests
{
    [Fact(DisplayName = "字段按声明顺序落位，可用高度足够时全部字段同时可见")]
    public void Every_field_is_visible_when_the_height_is_enough()
    {
        FormField[] fields =
        [
            Multiline("甲"),
            Multiline("乙"),
        ];

        FormLayoutPlan plan = FormLayout.Plan(fields, availableRows: 12);

        Assert.Equal(12, plan.Rows);
        Assert.Equal(
            [new FormFieldSlot(LabelRow: 0, InputRow: 1, InputRows: 5), new FormFieldSlot(LabelRow: 6, InputRow: 7, InputRows: 5)],
            plan.Slots);
        Assert.All(plan.Slots, slot => Assert.True(slot.InputRow + slot.InputRows <= plan.Rows));
    }

    [Fact(DisplayName = "剩余高度只分给可多行字段，单行字段保持一行输入")]
    public void Extra_rows_go_to_multiline_fields_only()
    {
        FormField[] fields =
        [
            Singleline("甲"),
            Multiline("乙"),
            Singleline("丙"),
        ];

        FormLayoutPlan plan = FormLayout.Plan(fields, availableRows: 10);

        Assert.Equal(
            [
                new FormFieldSlot(LabelRow: 0, InputRow: 1, InputRows: 1),
                new FormFieldSlot(LabelRow: 2, InputRow: 3, InputRows: 5),
                new FormFieldSlot(LabelRow: 8, InputRow: 9, InputRows: 1),
            ],
            plan.Slots);
    }

    [Fact(DisplayName = "可用高度不足时按每字段两行排布，内容总行数大于可见高度")]
    public void A_short_viewport_keeps_one_input_row_per_field()
    {
        FormField[] fields =
        [
            Multiline("甲"),
            Multiline("乙"),
            Multiline("丙"),
        ];

        FormLayoutPlan plan = FormLayout.Plan(fields, availableRows: 4);

        Assert.Equal(6, plan.Rows);
        Assert.Equal(
            [
                new FormFieldSlot(LabelRow: 0, InputRow: 1, InputRows: 1),
                new FormFieldSlot(LabelRow: 2, InputRow: 3, InputRows: 1),
                new FormFieldSlot(LabelRow: 4, InputRow: 5, InputRows: 1),
            ],
            plan.Slots);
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
        FormLayoutPlan plan = FormLayout.Plan([], availableRows: 7);

        Assert.Empty(plan.Slots);
        Assert.Equal(7, plan.Rows);
    }

    [Fact(DisplayName = "只读项占一行，剩余高度只分给可多行字段")]
    public void Read_only_items_take_one_row()
    {
        FormItem[] items =
        [
            new FormValue("固定 · 固定值", "值", Tone.Hint),
            Multiline("乙"),
            new FormField("丙"),
        ];

        FormLayoutPlan plan = FormLayout.Plan(items, availableRows: 10);

        Assert.Equal(
            [
                new FormFieldSlot(LabelRow: 0, InputRow: 0, InputRows: 1),
                new FormFieldSlot(LabelRow: 1, InputRow: 2, InputRows: 6),
                new FormFieldSlot(LabelRow: 8, InputRow: 9, InputRows: 1),
            ],
            plan.Slots);
        Assert.Equal(10, plan.Rows);
    }

    private static FormField Singleline(string label) => new(label);

    private static FormField Multiline(string label) => new(label, Multiline: true);
}