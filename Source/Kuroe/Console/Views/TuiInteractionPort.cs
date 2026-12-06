using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Input;
using Kuroe.Console.Ports;

namespace Kuroe.Console.Views;

/// <summary>交互端口的界面实现：九种读入各用一个标准模态会话，取消一律返回空值。
/// 单行、多行与多字段使用 Prompt，文件路径使用 OpenDialog 与 SaveDialog，选择使用带滚动条的 ListView，
/// 再确认使用双按钮对话框。判定仍由 <see cref="MultilineText"/> 与 <see cref="Confirmation"/> 给出。</summary>
/// <param name="application">界面应用实例，模态会话挂在它上面。</param>
internal sealed class TuiInteractionPort(IApplication application) : IInteractionPort
{
    /// <summary>选择对话框一次最多展示的行数。</summary>
    private const int MenuRows = 20;

    /// <inheritdoc/>
    public string? Ask(string label) => Text(AskText(label, secret: false));

    /// <inheritdoc/>
    public string? AskOptional(string label) => AskText(label, secret: false);

    /// <inheritdoc/>
    public string? AskSecret(string label) => Text(AskText(label, secret: true));

    /// <inheritdoc/>
    public string? AskMultiline(string label, string? initial = null)
    {
        MultilineEditor editor = new(initial)
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        Prompt<MultilineEditor, string> prompt = new(editor)
        {
            Title = label,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            ResultExtractor = value => MultilineText.Submitted(value.Text),
        };
        editor.Finished += text =>
        {
            prompt.Result = text;
            prompt.RequestStop();
        };
        prompt.Initialized += (_, _) => editor.SetFocus();
        prompt.Buttons[0].Title = "取消";
        prompt.Buttons[1].Title = "确定";

        string? result = application.Run(prompt) as string;
        prompt.Dispose();

        return result;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string>? AskFields(string title, IReadOnlyList<FormField> fields)
    {
        View form = new()
        {
            Width = Dim.Fill(),
            Height = fields.Count * 2,
        };
        List<TextField> inputs = [];
        for (int index = 0; index < fields.Count; index++)
        {
            FormField field = fields[index];
            int y = index * 2;
            form.Add(new Label
            {
                Text = field.Optional ? $"{field.Label}（可留空）" : field.Label,
                X = 0,
                Y = y,
                Width = Dim.Fill(),
                Height = 1,
            });
            TextField input = new()
            {
                Text = field.Initial ?? string.Empty,
                Secret = field.Secret,
                X = 0,
                Y = y + 1,
                Width = Dim.Fill(),
            };
            form.Add(input);
            inputs.Add(input);
        }

        Prompt<View, string[]> prompt = new(form)
        {
            Title = title,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            ResultExtractor = _ => [.. inputs.Select(input => input.Text?.Trim() ?? string.Empty)],
        };
        if (inputs.Count > 0)
        {
            prompt.Initialized += (_, _) => inputs[0].SetFocus();
        }

        prompt.Buttons[0].Title = "取消";
        prompt.Buttons[1].Title = "确定";

        string[]? result = application.Run(prompt) as string[];
        prompt.Dispose();

        return result;
    }

    /// <inheritdoc/>
    public string? AskOpenFile(string title)
    {
        OpenDialog dialog = new()
        {
            Title = title,
            OpenMode = OpenMode.File,
            AllowsMultipleSelection = false,
            MustExist = true,
        };
        application.Run(dialog);
        string? path = dialog.Canceled ? null : dialog.Path;
        dialog.Dispose();

        return Text(path);
    }

    /// <inheritdoc/>
    public string? AskSaveFile(string title)
    {
        SaveDialog dialog = new()
        {
            Title = title,
            OpenMode = OpenMode.File,
            MustExist = false,
        };
        application.Run(dialog);
        string? path = dialog.Canceled ? null : dialog.FileName;
        dialog.Dispose();

        return Text(path);
    }

    /// <inheritdoc/>
    public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
        where T : notnull
    {
        MenuDialog dialog = new(title, [.. choices.Select(label)]);
        int? picked = application.Run(dialog) as int?;
        dialog.Dispose();

        return picked is { } index
            ? MenuChoice<T>.Picked(choices[index])
            : MenuChoice<T>.Escape(cancel);
    }

    /// <inheritdoc/>
    public bool Confirm(string title, string confirmLabel, string keepLabel)
    {
        Dialog<int> dialog = new()
        {
            Title = title,
            Width = Dim.Fill(),
        };
        dialog.Add(new Label
        {
            Text = title,
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
        });
        dialog.AddButton(new Button { Title = confirmLabel });
        dialog.AddButton(new Button { Title = keepLabel });
        int? picked = application.Run(dialog) as int?;
        dialog.Dispose();

        return Confirmation.Accepted(picked ?? Confirmation.DefaultIndex, picked is null);
    }

    /// <summary>单行与凭据输入的标准会话，Ok 接受，Cancel 与 Esc 取消。</summary>
    private string? AskText(string label, bool secret)
    {
        Prompt<TextField, string> prompt = new()
        {
            Title = label,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            ResultExtractor = field => field.Text,
        };
        TextField field = prompt.GetWrappedView();
        field.Secret = secret;
        field.Width = Dim.Fill();
        prompt.Initialized += (_, _) => field.SetFocus();
        prompt.Buttons[0].Title = "取消";
        prompt.Buttons[1].Title = "确定";

        string? result = application.Run(prompt) as string;
        prompt.Dispose();

        return result;
    }

    /// <summary>提交的文本，空白视为取消。</summary>
    private static string? Text(string? result) => TextEntry.Accepted(result);

    /// <summary>带滚动条的列表选择会话，Enter 或双击接受当前项，Esc 取消。列表声明可见行数，对话框高度由边框与列表共同给出。</summary>
    internal sealed class MenuDialog : Dialog<int>
    {
        private readonly ListView _list;

        public MenuDialog(string title, IReadOnlyList<string> labels)
        {
            Title = title;
            Width = Dim.Fill();
            _list = new ListView
            {
                X = 0,
                Y = 0,
                Width = Dim.Fill(),
                Height = Math.Clamp(labels.Count, 1, MenuRows),
            };
            _list.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
            _list.SetSource(new ObservableCollection<string>(labels));
            _list.Accepting += (_, args) =>
            {
                if (_list.SelectedItem is { } index)
                {
                    Result = index;
                    args.Handled = true;
                    RequestStop();
                }
            };
            Add(_list);
            Initialized += (_, _) => _list.SetFocus();
        }
    }
}
