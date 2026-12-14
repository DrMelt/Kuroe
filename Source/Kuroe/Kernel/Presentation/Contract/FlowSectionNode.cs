namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>树元素的一个节点：标签与子节点。</summary>
/// <param name="Label">节点标签。</param>
public sealed record FlowSectionNode(string Label)
{
    /// <summary>子节点，按给出顺序。</summary>
    public IReadOnlyList<FlowSectionNode> Children { get; init; } = [];

    /// <summary>节点的语义色调，未给出时为普通。</summary>
    public FlowTone Tone { get; init; } = FlowTone.Normal;
}