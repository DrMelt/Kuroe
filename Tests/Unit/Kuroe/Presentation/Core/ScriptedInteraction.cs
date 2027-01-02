using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation.Tests;

/// <summary>脚本化交互替身：按序给出点中项、文本回答与确认结果，并记录问过的文案、多行初值与表单字段。
/// 点中项与回答按序列给出，序列用完即按取消处理；回答里给出 null 也表示取消；
/// 多行读入与表单字段没有回答时交出预填的初值；确认按序列给出，序列用完即按拒绝处理。</summary>
/// <remarks>按序号序列、文本回答序列与确认序列给出结果。</remarks>
/// <param name="picked">依次点中的序号，用完即取消。</param>
/// <param name="answers">依次给出的文本回答，null 表示取消，用完即取消。</param>
/// <param name="confirmations">依次给出的确认结果，用完即按拒绝处理。</param>
internal sealed class ScriptedInteraction(int[] picked, string?[] answers, bool[] confirmations) : IInteractionPort
{
    private readonly Queue<int> _picked = new(picked);
    private readonly Queue<string?> _answers = new(answers);
    private readonly Queue<bool> _confirmations = new(confirmations);

    /// <summary>按序号序列与文本回答序列给出结果。</summary>
    /// <param name="picked">依次点中的序号，用完即取消。</param>
    public ScriptedInteraction(params int[] picked) : this(picked, [])
    {
    }

    /// <summary>按序号序列与文本回答序列给出结果。</summary>
    /// <param name="picked">依次点中的序号，用完即取消。</param>
    /// <param name="answers">依次给出的文本回答，用完即取消。</param>
    public ScriptedInteraction(int[] picked, string?[] answers)
        : this(picked, answers, [])
    {
    }

    /// <summary>被问过的文案，按调用顺序。</summary>
    public List<string> Asked { get; } = [];

    /// <summary>多行读入给过的初值，按调用顺序；单行读入不记。</summary>
    public List<string?> Initials { get; } = [];

    /// <summary>按掩码读入问过的文案，按调用顺序；单行读入不记。</summary>
    public List<string> SecretAsks { get; } = [];

    /// <summary>多字段表单的标题与字段，按调用顺序。</summary>
    public List<(string Title, IReadOnlyList<FormField> Fields)> Forms { get; } = [];

    /// <summary>勾选树的标题、提示与模型，按调用顺序。</summary>
    public List<(string Title, string Hint, CheckTree Tree)> CheckedAsks { get; } = [];

    /// <summary>勾选树依次给出的勾选路径，null 表示取消；用完即按取消处理。</summary>
    public Queue<IReadOnlyList<string>?> CheckedSelections { get; } = new();

    /// <summary>文件选择对话框的标题与用途，按调用顺序；打开为 false，保存为 true。</summary>
    public List<(string Title, bool Save)> FileAsks { get; } = [];

    /// <summary>目录选择对话框的标题，按调用顺序。</summary>
    public List<string> DirectoryAsks { get; } = [];

    /// <inheritdoc/>
    public string? Ask(string label)
    {
        Asked.Add(label);

        return _answers.TryDequeue(out string? answer) ? answer : null;
    }

    /// <inheritdoc/>
    public string? AskOptional(string label) => Ask(label);

    /// <inheritdoc/>
    public string? AskSecret(string label)
    {
        SecretAsks.Add(label);

        return Ask(label);
    }

    /// <inheritdoc/>
    public string? AskMultiline(string label, string? initial = null)
    {
        Initials.Add(initial);
        Asked.Add(label);

        // 没有给出文本回答时，编辑器提交的就是预填的初值；没有初值即空回答，按取消处理
        return _answers.TryDequeue(out string? answer) ? answer : initial;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string>? AskFields(string title, IReadOnlyList<FormField> fields)
    {
        Forms.Add((title, fields));
        Asked.Add(title);
        List<string> values = [];
        foreach (FormField field in fields)
        {
            // 没有给出文本回答时，表单提交的就是预填的初值；没有初值即空回答，按取消处理
            string? answer = _answers.TryDequeue(out string? given) ? given : field.Initial;
            if (answer is null)
            {
                return null;
            }

            values.Add(answer);
        }

        return values;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string>? AskChecked(string title, string hint, CheckTree tree)
    {
        CheckedAsks.Add((title, hint, tree));
        Asked.Add(title);

        return CheckedSelections.TryDequeue(out IReadOnlyList<string>? selected) ? selected : null;
    }

    /// <inheritdoc/>
    public string? AskOpenFile(string title)
    {
        FileAsks.Add((title, false));
        Asked.Add(title);

        return _answers.TryDequeue(out string? answer) ? answer : null;
    }

    /// <inheritdoc/>
    public string? AskSaveFile(string title)
    {
        FileAsks.Add((title, true));
        Asked.Add(title);

        return _answers.TryDequeue(out string? answer) ? answer : null;
    }

    /// <inheritdoc/>
    public string? AskOpenDirectory(string title)
    {
        DirectoryAsks.Add(title);
        Asked.Add(title);

        return _answers.TryDequeue(out string? answer) ? answer : null;
    }

    /// <inheritdoc/>
    public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
        where T : notnull
    {
        Asked.Add(title);
        if (!_picked.TryDequeue(out int index))
        {
            return new MenuChoice<T>(cancel, Canceled: true);
        }

        return new MenuChoice<T>(choices[index], Canceled: false);
    }

    /// <inheritdoc/>
    public bool Confirm(string title, string confirmLabel, string keepLabel)
    {
        Asked.Add(title);

        return _confirmations.TryDequeue(out bool accepted) && accepted;
    }
}
