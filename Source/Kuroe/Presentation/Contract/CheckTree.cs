namespace Kuroe.Presentation.Contract;

/// <summary>勾选树：根节点与逐层子节点，节点携带路径、显示文本、初始勾选状态与整棵子树是否由工具目录完整给出。
/// 供交互端口以标准树的复选模式呈现，确认后交出勾选节点的路径。</summary>
/// <param name="Roots">根节点。</param>
public sealed record CheckTree(IReadOnlyList<CheckNode> Roots);

/// <summary>勾选树的一个节点：显示文本、节点路径、子节点、初始是否勾选与整棵子树是否由工具目录完整给出。</summary>
/// <param name="Text">节点显示文本。</param>
/// <param name="Path">节点路径，确认时按此路径交出。</param>
/// <param name="Children">子节点。</param>
/// <param name="Checked">初始是否勾选；为真时整棵子树一并勾选。</param>
/// <param name="Known">整棵子树都来自工具目录或可选前缀；为真时，整棵子树都勾选的分支可以交出分支路径而不扩大放行范围。</param>
public sealed record CheckNode(
    string Text,
    string Path,
    IReadOnlyList<CheckNode> Children,
    bool Checked = false,
    bool Known = false);
