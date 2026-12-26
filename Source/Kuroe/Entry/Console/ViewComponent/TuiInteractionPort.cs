using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

/// <summary>交互端口的界面实现：十种读入各用一个标准模态会话，取消一律返回空值。
/// 单行、多行与多字段使用 Prompt，多字段表单由 FormFieldsView 承载同时显示的字段；
/// 文件与目录路径使用 OpenDialog 与 SaveDialog，选择使用带滚动条的 ListView，再确认使用双按钮对话框。
/// 判定仍由 <see cref="MultilineText"/> 与 <see cref="Confirmation"/> 给出。</summary>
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
        FormFieldsView form = new(fields);
        Prompt<View, string[]> prompt = new(form)
        {
            Title = title,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            ResultExtractor = _ => [.. form.Values],
        };
        form.SubmitRequested += () =>
        {
            prompt.Result = [.. form.Values];
            prompt.RequestStop();
        };
        if (fields.Count > 0)
        {
            prompt.Initialized += (_, _) => form.FocusFirst();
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
    public string? AskOpenDirectory(string title)
    {
        OpenDialog dialog = new()
        {
            Title = title,
            OpenMode = OpenMode.Directory,
            AllowsMultipleSelection = false,
            MustExist = true,
        };
        application.Run(dialog);
        string? path = dialog.Canceled ? null : dialog.Path;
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
            ? new MenuChoice<T>(choices[index], Canceled: false)
            : new MenuChoice<T>(cancel, Canceled: true);
    }

    /// <inheritdoc/>
    public bool Confirm(string title, string confirmLabel, string keepLabel)
    {
        Confirmation confirmation = new(confirmLabel, keepLabel);
        ConfirmationDialog dialog = new(title, confirmation);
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

    /// <summary>再确认会话：按钮按保留现状、确认项的顺序排列，默认停在保留现状。
    /// 非泛型 Dialog 把按钮序号写入 Result，序号含义与 <see cref="Confirmation"/> 一致。</summary>
    internal sealed class ConfirmationDialog : Dialog
    {
        public ConfirmationDialog(string title, Confirmation confirmation)
        {
            Title = title;
            Width = Dim.Fill();
            Add(new Label
            {
                Text = title,
                X = 0,
                Y = 0,
                Width = Dim.Fill(),
                Height = 1,
            });

            Button keep = new() { Title = confirmation.KeepLabel };
            Button confirm = new() { Title = confirmation.ConfirmLabel };
            AddButton(keep);
            AddButton(confirm);

            confirm.IsDefault = false;
            keep.IsDefault = true;
            DefaultAcceptView = keep;
        }
    }
}
