using System.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Input;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

#pragma warning disable CS0618 // 只读与多行编辑仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.ViewComponent;

/// <summary>多字段表单的承载区：项按声明顺序纵向排列，每项占一行标题与一行以上的内容。标题形态一致，提示在标题右侧。
/// 可编辑字段的内容交 TextField 或 FormTextArea，只读项的内容按正文色调单行画出；多行输入高度跟随文本行数，
/// 内容高于可见区时由表单内部滚动，字段焦点与光标行带入可见范围。提交键由单行字段与多行字段交给整张表单，取值只按可编辑字段归一后交回调用方。</summary>
internal sealed class FormFieldsView : View
{
    private readonly IReadOnlyList<FormItem> _items;
    private readonly List<FormField> _editable = [];
    private readonly List<FormTitleView> _titles = [];
    private readonly List<View> _contents = [];
    private readonly List<View> _inputs = [];
    private readonly int[] _contentRows;
    private FormLayoutPlan? _plan;
    private int _planWidth = -1;

    /// <summary>按项声明顺序建立标题与内容，内容按可编辑或只读形态选择视图。</summary>
    /// <param name="items">表单项。</param>
    public FormFieldsView(IReadOnlyList<FormItem> items)
    {
        _items = items;
        _contentRows = new int[items.Count];
        Width = Dim.Fill();
        Height = Dim.Fill();
        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;

        for (int index = 0; index < items.Count; index++)
        {
            FormItem item = items[index];
            FormTitleView title = new(item.Label, item.Hint)
            {
                X = 0,
                Width = Dim.Fill(),
            };
            View content = Content(item);
            content.X = 0;
            content.Width = Dim.Fill();
            content.HasFocusChanged += (_, e) =>
            {
                if (e.NewValue)
                {
                    EnsureVisible(content);
                    FocusRowChanged?.Invoke(LabelRowOf(content));
                }
            };
            Add(title, content);
            _titles.Add(title);
            _contents.Add(content);
            _contentRows[index] = ContentRowsOf(content);
            if (content is FormTextArea area)
            {
                int itemIndex = index;
                area.LineCountChanged += () => UpdateContentRows(itemIndex);
                area.UnwrappedCursorPositionChanged += (_, position) => EnsureCursorVisible(itemIndex, position.Y);
            }

            if (item is FormField field)
            {
                _editable.Add(field);
                _inputs.Add(content);
            }
        }
    }

    /// <summary>多行字段请求提交整张表单。</summary>
    public event Action? SubmitRequested;

    /// <summary>焦点移入某一项，行号是表单内容区的内容行号。</summary>
    public event Action<int>? FocusRowChanged;

    /// <summary>内容行数变化，页面据此重新排布。</summary>
    public event Action? RowsChanged;

    /// <summary>表单内容占用的行数，按各项标题与内容行数计算。</summary>
    public int ContentRows => _contentRows.Sum(rows => FormLayout.LabelRows + Math.Max(FormLayout.MinimumContentRows, rows));

    /// <summary>各可编辑字段当前取值，按字段声明顺序；单行值去首尾空白，多行值保留换行并去掉末尾换行。</summary>
    public IReadOnlyList<string> Values =>
        [.. _editable.Select((item, index) => ValueOf(item, _inputs[index]))];

    /// <summary>各可编辑字段的输入视图，按字段声明顺序。</summary>
    internal IReadOnlyList<View> Inputs => _inputs;

    /// <summary>各项的标题视图，按项声明顺序。</summary>
    internal IReadOnlyList<FormTitleView> Titles => _titles;

    /// <summary>各项的内容视图，按项声明顺序；可编辑项是输入，只读项是只读文本。</summary>
    internal IReadOnlyList<View> Contents => _contents;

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
        FormLayoutPlan plan = FormLayout.Plan(_items, _contentRows, available);
        if (_plan is { } applied && applied.Rows == plan.Rows && _planWidth == width && applied.Slots.SequenceEqual(plan.Slots))
        {
            return;
        }

        _plan = plan;
        _planWidth = width;
        SetContentSize(new Size(width, plan.Rows));
        int maxOffset = Math.Max(0, plan.Rows - Math.Max(0, Viewport.Height));
        if (Viewport.Y > maxOffset)
        {
            Viewport = Viewport with { Y = maxOffset };
        }

        for (int index = 0; index < _items.Count; index++)
        {
            FormFieldSlot slot = plan.Slots[index];
            _titles[index].Y = slot.LabelRow;
            _contents[index].Y = slot.ContentRow;
            _contents[index].Height = Dim.Absolute(slot.ContentRows);
        }

        if (Focused is { } focused && _contents.Contains(focused))
        {
            EnsureVisible(focused);
        }
    }

    /// <summary>把获得焦点的输入带入可见范围；输入整体高于可见区时跟随当前光标行。</summary>
    /// <param name="input">获得焦点的输入。</param>
    private void EnsureVisible(View input)
    {
        if (!input.HasFocus || _plan is not { } plan)
        {
            return;
        }

        int itemIndex = _contents.IndexOf(input);
        if (itemIndex < 0)
        {
            return;
        }

        FormFieldSlot slot = plan.Slots[itemIndex];
        int top = slot.LabelRow;
        int rows = slot.ContentRow + slot.ContentRows - slot.LabelRow;
        if (input is FormTextArea area && rows > Viewport.Height)
        {
            top = slot.ContentRow + Math.Max(0, area.CurrentRow);
            rows = 1;
        }

        ScrollFormTo(top, rows, plan);
    }

    /// <summary>把多行输入的光标行带入可见范围。</summary>
    /// <param name="itemIndex">输入所属的表单项序号。</param>
    /// <param name="cursorRow">光标在输入内的行号。</param>
    private void EnsureCursorVisible(int itemIndex, int cursorRow)
    {
        if (_plan is not { } plan || itemIndex < 0 || itemIndex >= plan.Slots.Count)
        {
            return;
        }

        FormFieldSlot slot = plan.Slots[itemIndex];
        ScrollFormTo(slot.ContentRow + Math.Max(0, cursorRow), 1, plan);
        FocusRowChanged?.Invoke(slot.ContentRow + Math.Max(0, cursorRow));
    }

    /// <summary>内容视图所在项在表单内容区里的标题行，找不到时取首行。</summary>
    /// <param name="content">项的内容视图。</param>
    private int LabelRowOf(View content)
    {
        int itemIndex = _contents.IndexOf(content);
        if (itemIndex < 0 || _plan is not { } plan || itemIndex >= plan.Slots.Count)
        {
            return 0;
        }

        return plan.Slots[itemIndex].LabelRow;
    }

    /// <summary>把目标行带入可见范围，偏移只由排布与光标位置决定。</summary>
    /// <param name="top">目标起始行。</param>
    /// <param name="rows">目标占用行数。</param>
    /// <param name="plan">当前排布。</param>
    private void ScrollFormTo(int top, int rows, FormLayoutPlan plan)
    {
        int offset = FormLayout.ScrollToShow(Viewport.Y, top, rows, Viewport.Height, plan.Rows);
        if (offset != Viewport.Y)
        {
            Viewport = Viewport with { Y = offset };
        }
    }

    /// <summary>按内容视图给出当前内容行数：多行输入跟随行数，其余固定为最小行数。</summary>
    /// <param name="content">内容视图。</param>
    private static int ContentRowsOf(View content) =>
        content is FormTextArea area
            ? FormLayout.MultilineRows(area.Lines)
            : FormLayout.MinimumContentRows;

    /// <summary>多行输入行数变化后更新内容行数并请求重新排布。</summary>
    /// <param name="index">表单项序号。</param>
    private void UpdateContentRows(int index)
    {
        if (index < 0 || index >= _contents.Count || _contents[index] is not FormTextArea area)
        {
            return;
        }

        int rows = FormLayout.MultilineRows(area.Lines);
        if (_contentRows[index] == rows)
        {
            return;
        }

        _contentRows[index] = rows;
        RowsChanged?.Invoke();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>按项形态给出内容视图：可编辑字段交输入，只读项交只读文本。</summary>
    /// <param name="item">表单项。</param>
    private View Content(FormItem item) => item switch
    {
        FormField field => field.Multiline ? Multiline(field) : Singleline(field),
        FormValue value => Readonly(value),
        _ => throw new ArgumentOutOfRangeException(nameof(item)),
    };

    /// <summary>只读内容：按正文色调单行画出取值，不参与输入与焦点。</summary>
    /// <param name="value">只读项。</param>
    private static ToneLinesView Readonly(FormValue value)
    {
        ToneLinesView line = new()
        {
            CanFocus = false,
            TabStop = TabBehavior.NoStop,
        };
        line.Show([new PageLine(value.Value, Tone.Normal)]);

        return line;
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

/// <summary>表单中一项的标题行：标题按字段标题色调画出，提示按提示色调紧跟其后，不参与焦点。</summary>
internal sealed class FormTitleView : View
{
    private const int HintGapColumns = 2;

    /// <summary>按标题与提示建立一行标题。</summary>
    /// <param name="label">标题文本。</param>
    /// <param name="hint">标题旁的提示，没有时为空。</param>
    public FormTitleView(string label, string? hint)
    {
        Label = label;
        Hint = hint;
        Height = 1;
        CanFocus = false;
        TabStop = TabBehavior.NoStop;
    }

    /// <summary>标题文本。</summary>
    public string Label { get; }

    /// <summary>标题旁的提示，没有时为空。</summary>
    public string? Hint { get; }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(Tone.Input));
        AddStr(0, 0, Label);
        if (Hint is { Length: > 0 } hint)
        {
            int hintX = Label.GetColumns() + HintGapColumns;
            if (hintX < Viewport.Width)
            {
                SetAttribute(ToneAdapter.ToAttribute(Tone.Hint));
                AddStr(hintX, 0, hint);
            }
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }
}

/// <summary>表单中的多行输入：回车换行，Tab 与 Shift+Tab 交给表单切换字段，F2 或 Ctrl+Enter 请求提交整张表。
/// 文本行数变化时报告行数，供表单按行数调整输入高度。</summary>
internal sealed class FormTextArea : TextView
{
    private int _reportedLines;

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
        _reportedLines = Lines;
        CanFocus = true;
    }

    /// <summary>请求提交整张表单。</summary>
    public event Action? SubmitRequested;

    /// <summary>文本行数变化。</summary>
    public event Action? LineCountChanged;

    /// <inheritdoc/>
    public override void OnContentsChanged()
    {
        base.OnContentsChanged();
        NotifyLineCount();
    }

    /// <inheritdoc/>
    protected override void OnTextChanged()
    {
        base.OnTextChanged();
        NotifyLineCount();
    }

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

    /// <summary>行数变化时发出事件，水平输入与光标移动不触发。</summary>
    private void NotifyLineCount()
    {
        int lines = Lines;
        if (lines == _reportedLines)
        {
            return;
        }

        _reportedLines = lines;
        LineCountChanged?.Invoke();
    }
}

#pragma warning restore CS0618