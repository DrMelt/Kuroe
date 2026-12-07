using Kuroe.Console.Navigation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Ports;

/// <summary>页面内容来源给出的一页：一条按阅读顺序排列的块序列，另可带该页此刻可用的命令、
/// 正在展示的任务与执行快照、内容给出的动态下级页、本页页名与对话工作区。
/// 命令按页给出，交付完成后不再可用的命令随重载自然消失。</summary>
/// <param name="Blocks">页面的块序列，按阅读顺序排列。</param>
internal sealed record PageView(IReadOnlyList<IPageBlock> Blocks)
{
    /// <summary>该页此刻可用的命令，按菜单顺序。</summary>
    public IReadOnlyList<PageCommand> Commands { get; init; } = [];

    /// <summary>该页正在展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task { get; init; }

    /// <summary>该页正在展示的执行快照，没有时为空。</summary>
    public ExecutionSnapshot? Execution { get; init; }

    /// <summary>内容给出的动态下级页，按声明顺序。</summary>
    public IReadOnlyList<PageDescriptor> Children { get; init; } = [];

    /// <summary>内容给出的本页页名，为空时沿用页面描述的名字。</summary>
    public string? Name { get; init; }

    /// <summary>该页的对话工作区，没有时为块视图。</summary>
    public PageChat? Chat { get; init; }

    /// <summary>该页是否关注任务变化：任务变化到达时按正在展示的任务判断是否重读。</summary>
    public bool WatchesTaskChanges { get; init; }

    /// <summary>只有只读文本的一页：没有命令，也没有正在展示的快照与下级页。</summary>
    /// <param name="lines">只读内容行。</param>
    /// <param name="key">文本块的稳定标识，没有时为空。</param>
    public static PageView Text(IReadOnlyList<ContentLine> lines, string? key = null) =>
        new([new PageTextBlock(lines) { Key = key, Focusable = key is { Length: > 0 } }]);
}