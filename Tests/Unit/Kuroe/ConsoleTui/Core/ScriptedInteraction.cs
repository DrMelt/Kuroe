using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>脚本化交互替身：按序给出点中项与文本回答，并记录问过的文案。
/// 点中项按序号序列给出，序列用完即按取消处理；文本回答按序列给出，序列用完即按取消处理。</summary>
internal sealed class ScriptedInteraction : IInteractionPort
{
    private readonly Queue<int> _picked;
    private readonly Queue<string> _answers;

    /// <summary>按序号序列与文本回答序列给出结果。</summary>
    /// <param name="picked">依次点中的序号，用完即取消。</param>
    public ScriptedInteraction(params int[] picked) : this(picked, [])
    {
    }

    /// <summary>按序号序列与文本回答序列给出结果。</summary>
    /// <param name="picked">依次点中的序号，用完即取消。</param>
    /// <param name="answers">依次给出的文本回答，用完即取消。</param>
    public ScriptedInteraction(int[] picked, string[] answers)
    {
        _picked = new Queue<int>(picked);
        _answers = new Queue<string>(answers);
    }

    /// <summary>被问过的文案，按调用顺序。</summary>
    public List<string> Asked { get; } = [];

    /// <inheritdoc/>
    public string? Ask(string label)
    {
        Asked.Add(label);

        return _answers.TryDequeue(out string? answer) ? answer : null;
    }

    /// <inheritdoc/>
    public string? AskSecret(string label) => Ask(label);

    /// <inheritdoc/>
    public string? AskMultiline(string label) => Ask(label);

    /// <inheritdoc/>
    public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
        where T : notnull
    {
        Asked.Add(title);
        if (!_picked.TryDequeue(out int index))
        {
            return MenuChoice<T>.Escape(cancel);
        }

        return MenuChoice<T>.Picked(choices[index]);
    }

    /// <inheritdoc/>
    public bool Confirm(string title, string confirmLabel, string keepLabel) =>
        Confirmation.Accepted(Confirmation.DefaultIndex, canceled: false);
}