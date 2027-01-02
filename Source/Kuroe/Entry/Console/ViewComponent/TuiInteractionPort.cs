using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

/// <summary>交互端口的界面实现：十一种读入各用一个标准模态会话，取消一律返回空值。
/// 单行、多行与多字段使用 Prompt，多字段表单由 FormFieldsView 承载同时显示的字段；
/// 工具勾选使用标准树的复选模式；文件与目录路径使用 OpenDialog 与 SaveDialog，
/// 选择使用带滚动条的 ListView，再确认使用双按钮对话框。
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
    public IReadOnlyList<string>? AskChecked(string title, string hint, CheckTree tree)
    {
        CheckTreeDialog dialog = new(title, hint, tree);
        string[]? result = application.Run(dialog) as string[];
        dialog.Dispose();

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

    /// <summary>勾选树对话框：标准树的复选模式承载层级与勾选，空格切换勾选，Enter 确认，Esc 取消。
    /// 确认时按勾选状态交出节点路径：整棵子树都勾选且整棵子树由工具目录完整给出的分支交出其路径，
    /// 其他分支逐项交出勾选的子节点；单子分支不向上合并，以便保留目录外的具体路径。</summary>
    internal sealed class CheckTreeDialog : Dialog<string[]>
    {
        private readonly TreeView _tree;

        public CheckTreeDialog(string title, string hint, CheckTree tree)
        {
            Title = title;
            Width = Dim.Fill();
            Height = Dim.Fill();
            Label description = new()
            {
                Text = hint,
                X = 0,
                Y = 0,
                Width = Dim.Fill(),
                Height = 1,
            };
            _tree = new TreeView
            {
                X = 0,
                Y = 1,
                Width = Dim.Fill(),
                Height = Dim.Fill(),
                CanFocus = true,
                CheckboxMode = true,
            };
            List<ITreeNode> roots = [.. tree.Roots.Select(BuildNode)];
            _tree.AddObjects(roots);
            _tree.ExpandAll();
            foreach (TreeNode root in roots.OfType<TreeNode>())
            {
                SeedCheckStates(root);
            }

            Add(description, _tree);
            Button cancel = new() { Title = "取消" };
            Button ok = new() { Title = "确定", IsDefault = true };
            AddButton(cancel);
            AddButton(ok);
            DefaultAcceptView = ok;
            Accepting += (_, _) => Result = [.. CheckedPaths()];
            Initialized += (_, _) => _tree.SetFocus();
        }

        /// <summary>按勾选树模型建立标准树节点，模型挂在节点标签上。</summary>
        private static TreeNode BuildNode(CheckNode node)
        {
            TreeNode tree = new() { Text = node.Text, Tag = node };
            foreach (CheckNode child in node.Children)
            {
                tree.Children.Add(BuildNode(child));
            }

            return tree;
        }

        /// <summary>按模型勾选状态初始化树：已勾选节点交给标准树向整棵子树传播，未勾选节点继续看子节点。</summary>
        private void SeedCheckStates(TreeNode node)
        {
            if (node.Tag is not CheckNode model)
            {
                return;
            }

            if (model.Checked)
            {
                _tree.SetChecked(node, CheckState.Checked);

                return;
            }

            foreach (TreeNode child in node.Children.OfType<TreeNode>())
            {
                SeedCheckStates(child);
            }
        }

        /// <summary>按当前勾选状态整理路径：整棵子树都勾选的叶节点与目录内分支交出其路径，其他分支逐项交出勾选的子节点；
        /// 单子分支不把子路径合并成父路径，目录外的具体路径因此不会扩大放行范围。</summary>
        private List<string> CheckedPaths()
        {
            List<string> paths = [];
            Collect(_tree.Objects ?? [], paths);

            return paths;
        }

        /// <summary>收集勾选节点路径：整棵子树都勾选的叶节点与目录内分支交出其路径，目录外或含目录外子节点的分支向下展开；
        /// 单子分支不把子路径合并成父路径，目录外的具体路径因此不会扩大放行范围。</summary>
        private void Collect(IEnumerable<ITreeNode> nodes, List<string> paths)
        {
            foreach (ITreeNode item in nodes)
            {
                if (item is not TreeNode node || node.Tag is not CheckNode model)
                {
                    continue;
                }

                CheckState state = _tree.GetCheckState(node);
                if (state == CheckState.Checked
                    && (node.Children.Count == 0 || model.Checked || (model.Known && node.Children.Count > 1)))
                {
                    paths.Add(model.Path);
                }
                else if (state != CheckState.UnChecked)
                {
                    Collect(node.Children, paths);
                }
            }
        }
    }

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
