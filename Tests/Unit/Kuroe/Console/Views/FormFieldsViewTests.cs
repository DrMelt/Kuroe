using System.Drawing;
using Kuroe.Console.Input;
using Kuroe.Console.Views;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>表单承载区：单行与多行字段各交对应输入，多行输入高度跟随文本行数且最少三行，
/// 内容高于可见区时由表单滚动承载，多行字段用 F2 或 Ctrl+Enter 请求提交整张表。</summary>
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

    [Fact(DisplayName = "可见高度不足时多行输入保持最小一行，由表单滚动承载")]
    public void A_short_form_scrolls_with_the_minimum_multiline_height()
    {
        using FormFieldsView form = Form(multiline: 3);

        form.Layout(new Size(60, 4));

        Assert.Equal(6, form.GetContentSize().Height);
        Assert.Equal(4, form.Viewport.Height);
        Assert.All(form.Inputs, input => Assert.Equal(FormLayout.MinimumMultilineRows, input.Frame.Height));
        Assert.All(form.Inputs, input => Assert.True(input.Frame.Y + input.Frame.Height <= form.GetContentSize().Height));
    }

    [Fact(DisplayName = "多行输入按初值行数取初始高度")]
    public void Multiline_input_uses_the_initial_text_height()
    {
        using FormFieldsView form = new([new FormField("多行", "一\n二\n三\n四", Multiline: true)]);
        form.Layout(new Size(60, 20));

        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[0]);

        Assert.Equal(4, area.Frame.Height);
    }

    [Fact(DisplayName = "多行输入高度跟随文本行数，删除行后回落到最小行数")]
    public void Multiline_input_height_follows_the_line_count()
    {
        using FormFieldsView form = new([new FormField("多行", Multiline: true)]);
        form.Layout(new Size(60, 20));
        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[0]);
        Assert.Equal(FormLayout.MinimumMultilineRows, area.Frame.Height);

        area.Text = "一\n二\n三\n四\n五";
        form.Layout(new Size(60, 20));

        Assert.Equal(5, area.Frame.Height);

        area.Text = "一\n二";
        form.Layout(new Size(60, 20));

        Assert.Equal(2, area.Frame.Height);
    }

    [Fact(DisplayName = "多行输入没有高度上限，内容高于可见区时由表单滚动")]
    public void Multiline_input_grows_without_a_limit_and_the_form_scrolls()
    {
        using FormFieldsView form = new([new FormField("多行", Multiline: true)]);
        form.Layout(new Size(60, 10));
        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[0]);

        area.Text = string.Join('\n', Enumerable.Range(0, 30).Select(index => $"{index}"));
        form.Layout(new Size(60, 10));

        Assert.Equal(30, area.Frame.Height);
        Assert.Equal(31, form.GetContentSize().Height);
        Assert.True(form.GetContentSize().Height > form.Viewport.Height);
    }

    [Fact(DisplayName = "多行输入高于可见区时表单滚动跟随光标行")]
    public void The_form_scrolls_to_the_multiline_cursor()
    {
        using FormFieldsView form = new([new FormField("多行", Multiline: true)]);
        form.Layout(new Size(60, 5));
        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[0]);
        area.Text = string.Join('\n', Enumerable.Range(0, 10).Select(index => $"{index}"));
        form.Layout(new Size(60, 5));
        form.FocusFirst();

        area.InsertionPoint = new Point(0, 9);

        Assert.True(form.Viewport.Y > 0);
        Assert.True(form.Viewport.Y + form.Viewport.Height > 10);
    }

    [Fact(DisplayName = "多行输入回落后表单滚动偏移收敛到内容范围")]
    public void The_form_scroll_offset_clamps_when_the_input_shrinks()
    {
        using FormFieldsView form = new([new FormField("多行", Multiline: true)]);
        form.Layout(new Size(60, 5));
        FormTextArea area = Assert.IsType<FormTextArea>(form.Inputs[0]);
        area.Text = string.Join('\n', Enumerable.Range(0, 20).Select(index => $"{index}"));
        form.Layout(new Size(60, 5));
        form.FocusFirst();
        area.InsertionPoint = new Point(0, 19);
        Assert.True(form.Viewport.Y > 0);

        area.Text = "一\n二";
        form.Layout(new Size(60, 5));

        Assert.Equal(5, form.GetContentSize().Height);
        Assert.Equal(0, form.Viewport.Y);
    }

    [Fact(DisplayName = "多行输入只在行数变化时报告，水平输入与光标移动不触发")]
    public void Multiline_input_reports_line_count_changes()
    {
        using FormTextArea area = new();
        int changes = 0;
        area.LineCountChanged += () => changes++;

        area.Text = "一";
        Assert.Equal(0, changes);

        area.Text = "一\n二";
        Assert.Equal(1, changes);

        area.Text = "一\n二\n三";
        Assert.Equal(2, changes);

        area.Text = "一";
        Assert.Equal(3, changes);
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
            new FormValue("固定", "值", "固定值"),
            new FormField("目标"),
            new FormValue("放行", "—", "自动放行"),
        ]);
        form.Layout(new Size(60, 12));

        TextField field = Assert.IsType<TextField>(Assert.Single(form.Inputs));
        field.Text = " 内容 ";

        Assert.Equal(["内容"], form.Values);
    }

    [Fact(DisplayName = "每个项都有统一样式的标题，只读项在标题旁给出来源提示")]
    public void Every_item_has_a_title_and_hint()
    {
        using FormFieldsView form = new(
        [
            new FormField("目标"),
            new FormValue("固定", "写死的值", "固定值"),
            new FormField("名称", Optional: true),
        ]);
        form.Layout(new Size(60, 12));

        Assert.Equal(["目标", "固定", "名称"], form.Titles.Select(title => title.Label));
        Assert.Equal([null, "固定值", "可留空"], form.Titles.Select(title => title.Hint));
        Assert.Equal(3, form.Contents.Count);
        Assert.IsType<TextField>(form.Contents[0]);
        ToneLinesView readOnly = Assert.IsType<ToneLinesView>(form.Contents[1]);
        Assert.False(readOnly.CanFocus);
        Assert.Equal(2, form.Titles[1].Frame.Y);
        Assert.Equal(3, readOnly.Frame.Y);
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