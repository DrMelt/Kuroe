using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>页面树：根节点与逐层子节点的文本，节点可以携带动作。树页的层级由内容给出，渲染由界面库的标准树视图承担。</summary>
/// <param name="Roots">根节点。</param>
internal sealed record PageTree(IReadOnlyList<PageTreeNode> Roots);

/// <summary>树的一个节点：文本、子节点、可选动作与呈现色调。</summary>
/// <param name="Text">节点文本。</param>
/// <param name="Children">子节点。</param>
/// <param name="Action">节点的动作，没有时为只读节点。</param>
/// <param name="Tone">节点的呈现色调。</param>
internal sealed record PageTreeNode(
    string Text,
    IReadOnlyList<PageTreeNode> Children,
    PageRowAction? Action = null,
    Tone Tone = Tone.Normal);