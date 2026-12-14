using Terminal.Gui.ViewBase;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.ViewComponent;

/// <summary>页面内的表单区：标题行、可滚动表单与底部提交提示。焦点交给首个可编辑字段，
/// 提交键由表单内的字段交给整张表单并冒泡到页面容器。表单保留自身视口，内容高于可见区时由表单内部滚动。</summary>
internal sealed class FormPane : View
{
    private const int TitleRows = 1;
    private const int HintRows = 1;

    private readonly FormFieldsView _fields;

    /// <summary>按页面表单建立标题、表单与提示。</summary>
    /// <param name="form">页面表单。</param>
    public FormPane(PageForm form)
    {
        CanFocus = true;
        TabStop = TabBehavior.NoStop;

        ToneLinesView title = new()
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
            CanFocus = false,
        };
        title.Show([new PageLine(form.Title, Tone.Section)]);

        _fields = new FormFieldsView(form.Items)
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
        };
        _fields.SubmitRequested += () => SubmitRequested?.Invoke();
        _fields.FocusRowChanged += row => FocusRowChanged?.Invoke(row + TitleRows);
        _fields.RowsChanged += () => RowsChanged?.Invoke();

        ToneLinesView hint = new()
        {
            X = 0,
            Y = Pos.AnchorEnd(1),
            Width = Dim.Fill(),
            Height = 1,
            CanFocus = false,
        };
        hint.Show([new PageLine(form.Hint, Tone.Hint)]);

        Add(title, _fields, hint);
    }

    /// <summary>表单请求提交，页面容器据此读取取值并交给页面控制器。</summary>
    public event Action? SubmitRequested;

    /// <summary>焦点在表单内移动，行号是表单内容区的内容行号。</summary>
    public event Action<int>? FocusRowChanged;

    /// <summary>表单内容行数变化，页面据此重新排布。</summary>
    public event Action? RowsChanged;

    /// <summary>表单占用的内容行数：标题、字段与提交提示。</summary>
    public int ContentRows => TitleRows + _fields.ContentRows + HintRows;

    /// <summary>可编辑字段当前取值，按字段声明顺序。</summary>
    public IReadOnlyList<string> Values => _fields.Values;

    /// <summary>把焦点交给首个可编辑字段。</summary>
    public void FocusFirst() => _fields.FocusFirst();

    /// <summary>请求提交整张表单。</summary>
    public void Submit() => SubmitRequested?.Invoke();
}