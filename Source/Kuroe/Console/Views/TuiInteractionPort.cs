using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Input;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Views;

/// <summary>交互端口的界面实现：六种读入各用一个模态会话，取消一律返回空值。
/// 判定仍由 <see cref="MenuCursor"/>、<see cref="MultilineBuffer"/> 与 <see cref="Confirmation"/> 给出。</summary>
/// <param name="application">界面应用实例，模态会话挂在它上面。</param>
internal sealed class TuiInteractionPort(IApplication application) : IInteractionPort
{
    /// <summary>正文滚动回调，页面容器在构造后接上。</summary>
    public Action<int>? ScrollBody { get; set; }

    /// <inheritdoc/>
    public string? Ask(string label)
    {
        TextDialog dialog = new(label, secret: false);

        return Text(application.Run(dialog));
    }

    /// <inheritdoc/>
    public string? AskOptional(string label)
    {
        TextDialog dialog = new(label, secret: false);

        // 空输入保留为空串，只有 Esc 才算取消
        return application.Run(dialog) as string;
    }

    /// <inheritdoc/>
    public string? AskSecret(string label)
    {
        TextDialog dialog = new(label, secret: true);

        return Text(application.Run(dialog));
    }

    /// <inheritdoc/>
    public string? AskMultiline(string label, string? initial = null)
    {
        MultilineDialog dialog = new(label, initial);

        // 多行内容原样交出，只有 Esc 或没有输入任何内容才算取消，空回答的判定归交付端口
        return application.Run(dialog) as string;
    }

    /// <inheritdoc/>
    public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
        where T : notnull
    {
        MenuDialog dialog = new(title, [.. choices.Select(label)], ScrollBody);
        int? picked = application.Run(dialog) as int?;

        return picked is { } index
            ? MenuChoice<T>.Picked(choices[index])
            : MenuChoice<T>.Escape(cancel);
    }

    /// <inheritdoc/>
    public bool Confirm(string title, string confirmLabel, string keepLabel)
    {
        Confirmation confirmation = new(confirmLabel, keepLabel);
        MenuChoice<int> picked = Choose(title, [.. Enumerable.Range(0, confirmation.Choices.Count)], index => confirmation.Choices[index], Confirmation.DefaultIndex);

        return Confirmation.Accepted(picked.Value, picked.Canceled);
    }

    /// <summary>提交的文本，空白视为取消。</summary>
    private static string? Text(object? result) => TextEntry.Accepted(result as string);

    /// <summary>单行与凭据输入的模态会话，Enter 接受，Esc 取消。</summary>
    private sealed class TextDialog : Dialog<string>
    {
        private readonly TextField _field;

        public TextDialog(string label, bool secret)
        {
            Title = label;
            Width = Dim.Fill();
            Height = 7;
            _field = new TextField
            {
                X = 0,
                Y = 1,
                Width = Dim.Fill(),
                Secret = secret,
            };
            Add(new ToneLabelView(label, Tone.Input) { X = 0, Y = 0, Width = Dim.Fill(), Height = 1 }, _field);
            Initialized += (_, _) => _field.SetFocus();
            Accepted += (_, _) => Result = _field.Text;
        }
    }

    /// <summary>多行输入的模态会话，单独一行终止符提交，Esc 取消；给出初值时编辑器以初值预填，用户仍可修改。</summary>
    private sealed class MultilineDialog : Dialog<string>
    {
        private readonly MultilineEditor _editor;

        public MultilineDialog(string label, string? initial)
        {
            Title = label;
            Width = Dim.Fill();
            Height = Dim.Fill();
            _editor = new MultilineEditor(initial) { X = 0, Y = 1, Width = Dim.Fill(), Height = Dim.Fill() };
            Add(new ToneLabelView(
                $"多行输入：回车换行，单独一行 {MultilineBuffer.Terminator} 提交，Esc 取消。",
                Tone.Input)
            {
                X = 0,
                Y = 0,
                Width = Dim.Fill(),
                Height = 1,
            }, _editor);
            _editor.Finished += text =>
            {
                Result = text;
                RequestStop();
            };
            Initialized += (_, _) => _editor.SetFocus();
        }
    }

    /// <summary>带框选择的模态会话，Enter 接受当前项，Esc 取消。</summary>
    private sealed class MenuDialog : Dialog<int>
    {
        private readonly MenuListView<string> _list;

        public MenuDialog(string title, IReadOnlyList<string> labels, Action<int>? scrollBody)
        {
            Title = title;
            Width = Dim.Fill();
            Height = Dim.Auto();
            _list = new MenuListView<string>(labels, label => label, scrollBody)
            {
                X = 0,
                Y = 0,
                Width = Dim.Fill(),
                Height = Math.Min(Math.Max(1, labels.Count), MenuListView<string>.MaxRows),
            };
            _list.Picked += index =>
            {
                Result = index;
                RequestStop();
            };
            Add(_list);
            Initialized += (_, _) => _list.SetFocus();
        }
    }
}