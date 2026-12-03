using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>交互端口替身：按给定序号序列逐次返回选择结果，序列用完即按取消处理。</summary>
internal sealed class ScriptedInteraction : IInteractionPort
{
    private readonly Queue<int> _picked;

    /// <summary>按序号序列返回选择结果。</summary>
    public ScriptedInteraction(params int[] picked) => _picked = new Queue<int>(picked);

    /// <summary>被问过的标签，按调用顺序。</summary>
    public List<string> Asked { get; } = [];

    /// <inheritdoc/>
    public string? Ask(string label)
    {
        Asked.Add(label);

        return null;
    }

    /// <inheritdoc/>
    public string? AskSecret(string label) => Ask(label);

    /// <inheritdoc/>
    public string? AskMultiline(string label) => Ask(label);

    /// <inheritdoc/>
    public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
        where T : notnull
    {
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