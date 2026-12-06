using System.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Input;
using Kuroe.Console.Ports;

#pragma warning disable CS0618 // 只读与多行编辑仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.Views;

/// <summary>多字段表单的承载区：项按声明顺序纵向排列，可编辑字段占一行标签与一行以上的输入，只读项占一行。
/// 单行字段交 TextField，多行字段交 FormTextArea；所有项按可用高度同时显示，放不下时由自身滚动承载。
/// 提交键由单行字段与多行字段交给整张表单，取值只按可编辑字段归一后交回调用方。</summary>
internal sealed class FormFieldsView : View
{
    private readonly IReadOnlyList<FormItem> _items;
    private readonly List<FormField> _editable = [];
    private readonly List<View> _labels = [];
    private readonly List<View> _inputs = [];
    private readonly int[] _inputOf;
    private FormLayoutPlan? _plan;
    private int _planWidth = -1;

    /// <summary>按项声明顺序建立标签、只读行与输入。</summary>
    /// <param name="items">表单项。</param>
    public FormFieldsView(IReadOnlyList<FormItem> items)
    {
        _items = items;
        _inputOf = new int[items.Count];
        Width = Dim.Fill();
        Height = Dim.Fill();
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;

        for (int index = 0; index < items.Count; index++)
        {
            switch (items[index])
            {
                case FormField field:
                    Label label = new()
                    {
                        Text = field.Optional ? $"{field.Label}（可留空）" : field.Label,
                        X = 0,
                        Width = Dim.Fill(),
                        Height = 1,
                    };
                    View input = field.Multiline ? Multiline(field) : Singleline(field);
                    input.X = 0;
                    input.Width = Dim.Fill();
                    input.HasFocusChanged += (_, _) => EnsureVisible(input);
                    Add(label, input);
                    _labels.Add(label);
                    _editable.Add(field);
                    _inputs.Add(input);
                    _inputOf[index] = _inputs.Count - 1;

                    break;

                case FormValue value:
                    ToneLinesView line = new()
                    {
                        X = 0,
                        Width = Dim.Fill(),
                        Height = 1,
                        CanFocus = false,
                        TabStop = TabBehavior.NoStop,
                    };
                    line.Show([new ContentLine($"{value.Label}：{value.Value}", value.Tone)]);
                    Add(line);
                    _labels.Add(line);
                    _inputOf[index] = -1;

                    break;
            }
        }
    }

    /// <summary>多行字段请求提交整张表单。</summary>
    public event Action? SubmitRequested;

    /// <summary>各可编辑字段当前取值，按字段声明顺序；单行值去首尾空白，多行值保留换行并去掉末尾换行。</summary>
    public IReadOnlyList<string> Values =>
        [.. _editable.Select((item, index) => ValueOf(item, _inputs[index]))];

    /// <summary>各可编辑字段的输入视图，按字段声明顺序。</summary>
    internal IReadOnlyList<View> Inputs => _inputs;

    /// <summary>把焦点交给首个字段的输入。</summary>
    public void FocusFirst()
    {
        if (_inputs.Count > 0)
        {
            _inputs[0].SetFocus();
        }
    }

    /// <inheritdoc/>
    protected override void OnSubViewLayout(LayoutEventArgs args)
    {
        base.OnSubViewLayout(args);

        int width = Math.Max(1, Viewport.Width);
        int available = Math.Max(1, Viewport.Height);
        FormLayoutPlan plan = FormLayout.Plan(_items, available);
        if (_plan is { } applied && applied.Rows == plan.Rows && _planWidth == width && applied.Slots.SequenceEqual(plan.Slots))
        {
            return;
        }

        _plan = plan;
        _planWidth = width;
        SetContentSize(new Size(width, plan.Rows));
        for (int index = 0; index < _items.Count; index++)
        {
            FormFieldSlot slot = plan.Slots[index];
            _labels[index].Y = slot.LabelRow;
            int inputIndex = _inputOf[index];
            if (inputIndex < 0)
            {
                continue;
            }

            _inputs[inputIndex].Y = slot.InputRow;
            _inputs[inputIndex].Height = Dim.Absolute(slot.InputRows);
        }
    }

    /// <summary>把获得焦点的输入带入可见范围，字段高于可见区时对齐字段顶部。</summary>
    /// <param name="input">获得焦点的输入。</param>
    private void EnsureVisible(View input)
    {
        if (!input.HasFocus || _plan is not { } plan)
        {
            return;
        }

        int inputIndex = _inputs.IndexOf(input);
        int itemIndex = inputIndex < 0 ? -1 : Array.IndexOf(_inputOf, inputIndex);
        if (itemIndex < 0)
        {
            return;
        }

        FormFieldSlot slot = plan.Slots[itemIndex];
        int top = slot.LabelRow;
        int rows = slot.InputRows + FormLayout.LabelRows;
        int offset = FormLayout.ScrollToShow(Viewport.Y, top, rows, Viewport.Height, plan.Rows);
        if (offset != Viewport.Y)
        {
            Viewport = Viewport with { Y = offset };
        }
    }

    /// <summary>单行输入，凭据按掩码回显，F2 或 Ctrl+Enter 请求提交整张表。</summary>
    /// <param name="field">字段。</param>
    private TextField Singleline(FormField field)
    {
        TextField input = new()
        {
            Text = field.Initial ?? string.Empty,
            Secret = field.Secret,
        };
        input.KeyDown += (_, key) => SubmitOnKey(key);

        return input;
    }

    /// <summary>提交键交给整张表单，其余按键照常处理。</summary>
    /// <param name="key">按下的键。</param>
    private void SubmitOnKey(Key key)
    {
        if (key != Key.F2 && key != Key.Enter.WithCtrl)
        {
            return;
        }

        key.Handled = true;
        SubmitRequested?.Invoke();
    }

    /// <summary>多行输入，提交键交给整张表单。</summary>
    /// <param name="field">字段。</param>
    private FormTextArea Multiline(FormField field)
    {
        FormTextArea area = new(field.Initial);
        area.SubmitRequested += () => SubmitRequested?.Invoke();

        return area;
    }

    /// <summary>字段取值：单行去首尾空白，多行归一换行并去掉末尾换行。</summary>
    /// <param name="field">字段。</param>
    /// <param name="input">承载该字段的输入。</param>
    private static string ValueOf(FormField field, View input)
    {
        if (field.Multiline && input is TextView text)
        {
            return (text.Text ?? string.Empty).ReplaceLineEndings("\n").TrimEnd('\n');
        }

        return input is TextField single ? single.Text?.Trim() ?? string.Empty : string.Empty;
    }
}

/// <summary>表单中的多行输入：回车换行，Tab 与 Shift+Tab 交给表单切换字段，F2 或 Ctrl+Enter 请求提交整张表。</summary>
internal sealed class FormTextArea : TextView
{
    /// <summary>空编辑区。</summary>
    public FormTextArea()
        : this(null)
    {
    }

    /// <summary>以初值建立编辑区，初值作为已有内容。</summary>
    /// <param name="initial">初值，可为空。</param>
    public FormTextArea(string? initial)
    {
        Multiline = true;
        WordWrap = false;
        TabKeyAddsTab = false;
        Text = initial ?? string.Empty;
        CanFocus = true;
    }

    /// <summary>请求提交整张表单。</summary>
    public event Action? SubmitRequested;

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (key != Key.F2 && key != Key.Enter.WithCtrl)
        {
            return base.OnKeyDown(key);
        }

        key.Handled = true;
        SubmitRequested?.Invoke();

        return true;
    }
}

#pragma warning restore CS0618