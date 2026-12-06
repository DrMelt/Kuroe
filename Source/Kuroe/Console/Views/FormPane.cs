using Terminal.Gui.ViewBase;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Views;

/// <summary>页面内的表单区：标题行、可滚动表单与底部提交提示。焦点交给首个可编辑字段，
/// 提交键由表单内的字段交给整张表单并冒泡到页面容器。</summary>
internal sealed class FormPane : View
{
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
        title.Show([new ContentLine(form.Title, Tone.Section)]);

        _fields = new FormFieldsView(form.Items)
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
        };
        _fields.SubmitRequested += () => SubmitRequested?.Invoke();

        ToneLinesView hint = new()
        {
            X = 0,
            Y = Pos.AnchorEnd(1),
            Width = Dim.Fill(),
            Height = 1,
            CanFocus = false,
        };
        hint.Show([new ContentLine(form.Hint, Tone.Hint)]);

        Add(title, _fields, hint);
    }

    /// <summary>表单请求提交，页面容器据此读取取值并交给页面控制器。</summary>
    public event Action? SubmitRequested;

    /// <summary>可编辑字段当前取值，按字段声明顺序。</summary>
    public IReadOnlyList<string> Values => _fields.Values;

    /// <summary>把焦点交给首个可编辑字段。</summary>
    public void FocusFirst() => _fields.FocusFirst();

    /// <summary>请求提交整张表单。</summary>
    public void Submit() => SubmitRequested?.Invoke();
}