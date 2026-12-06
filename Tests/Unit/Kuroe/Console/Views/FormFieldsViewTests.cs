using System.Drawing;
using Kuroe.Console.Input;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>表单承载区：单行与多行字段各交对应输入，全部字段按可用高度同时可见，
/// 放不下时内容高度按最小行数承载滚动，多行字段用 F2 或 Ctrl+Enter 请求提交整张表。</summary>
public sealed class FormFieldsViewTests
{
    [Fact(DisplayName = "单行字段交输入框，多行字段交多行编辑")]
    public void Field_kind_selects_the_input_view()
    {
        using FormFieldsView form = new(
        [
            new FormField("单行"),
            new FormField("多行", Multiline: true),
        ]);

        form.Layout(new Size(60, 12));

        Assert.IsType<TextField>(form.Inputs[0]);
        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[1]);
        Assert.True(form.CanFocus);
        Assert.True(form.Inputs[0].CanFocus);
        Assert.True(area.CanFocus);
        Assert.False(area.TabKeyAddsTab);
    }

    [Fact(DisplayName = "表单获得焦点后首个字段的输入获得焦点")]
    public void The_first_input_takes_focus_with_the_form()
    {
        using FormFieldsView form = Form(multiline: 2);
        form.Layout(new Size(60, 12));

        form.FocusFirst();

        Assert.True(form.Inputs[0].HasFocus);
    }

    [Fact(DisplayName = "表单内向前切换焦点时落到下一个字段")]
    public void Forward_focus_advances_to_the_next_field()
    {
        using FormFieldsView form = Form(multiline: 2);
        form.Layout(new Size(60, 12));
        form.FocusFirst();

        Assert.True(form.AdvanceFocus(NavigationDirection.Forward, TabBehavior.TabStop));

        Assert.True(form.Inputs[1].HasFocus);
    }

    [Fact(DisplayName = "可用高度足够时全部字段同时可见，内容高度取可见高度")]
    public void Every_input_is_visible_when_the_height_is_enough()
    {
        using FormFieldsView form = Form(multiline: 3);

        form.Layout(new Size(60, 12));

        Assert.Equal(12, form.GetContentSize().Height);
        Assert.All(form.Inputs, input => Assert.True(input.Frame.Y + input.Frame.Height <= form.GetContentSize().Height));
    }

    [Fact(DisplayName = "可用高度不足时内容高度按每字段两行承载，输入保持一行并进入滚动范围")]
    public void A_short_form_scrolls_with_one_row_per_input()
    {
        using FormFieldsView form = Form(multiline: 3);

        form.Layout(new Size(60, 4));

        Assert.Equal(6, form.GetContentSize().Height);
        Assert.Equal(4, form.Viewport.Height);
        Assert.All(form.Inputs, input => Assert.Equal(1, input.Frame.Height));
        Assert.All(form.Inputs, input => Assert.True(input.Frame.Y + input.Frame.Height <= form.GetContentSize().Height));
    }

    [Fact(DisplayName = "多行字段按 F2 或 Ctrl+Enter 请求提交整张表")]
    public void The_multiline_input_requests_one_submission_for_the_form()
    {
        using FormFieldsView form = Form(multiline: 1);
        form.Layout(new Size(60, 12));
        int submitted = 0;
        form.SubmitRequested += () => submitted++;
        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[0]);

        Assert.True(area.NewKeyDownEvent(Key.F2));
        Assert.Equal(1, submitted);
        Assert.True(area.NewKeyDownEvent(Key.Enter.WithCtrl));
        Assert.Equal(2, submitted);
    }

    [Fact(DisplayName = "取值按字段形态归一：单行去首尾空白，多行保留换行并去掉末尾换行")]
    public void Values_follow_the_field_kind()
    {
        using FormFieldsView form = new(
        [
            new FormField("单行"),
            new FormField("多行", Multiline: true),
        ]);
        form.Layout(new Size(60, 12));
        TextField single = Assert.IsType<TextField>(form.Inputs[0]);
        FormTextArea multiline = Assert.IsType<FormTextArea>(form.Inputs[1]);

        single.Text = " 单行 ";
        multiline.Text = "第一行\r\n第二行\n\n";

        Assert.Equal(["单行", "第一行\n第二行"], form.Values);
    }

    [Fact(DisplayName = "只读项不产生输入，取值只按可编辑字段给出")]
    public void Read_only_items_do_not_produce_inputs()
    {
        using FormFieldsView form = new(
        [
            new FormValue("固定 · 固定值", "值", Tone.Hint),
            new FormField("目标"),
            new FormValue("放行 · 自动放行", "自动放行", Tone.Hint),
        ]);
        form.Layout(new Size(60, 12));

        TextField field = Assert.IsType<TextField>(Assert.Single(form.Inputs));
        field.Text = " 内容 ";

        Assert.Equal(["内容"], form.Values);
    }

    [Fact(DisplayName = "焦点在单行字段时 F2 或 Ctrl+Enter 提交整张表")]
    public void Singleline_input_requests_one_submission()
    {
        using FormFieldsView form = new([new FormField("单行")]);
        form.Layout(new Size(60, 12));
        int submitted = 0;
        form.SubmitRequested += () => submitted++;

        Assert.True(form.Inputs[0].NewKeyDownEvent(Key.F2));
        Assert.Equal(1, submitted);
        Assert.True(form.Inputs[0].NewKeyDownEvent(Key.Enter.WithCtrl));
        Assert.Equal(2, submitted);
    }

    private static FormFieldsView Form(int multiline)
    {
        FormField[] fields =
        [
            .. Enumerable.Range(0, multiline).Select(index => new FormField($"字段 {index}", Multiline: true)),
        ];

        return new FormFieldsView(fields);
    }
}