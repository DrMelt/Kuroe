using Kuroe.Console.Navigation;

namespace Kuroe.Console.PortContract;

/// <summary>页面文档：页面 ViewModel、该页此刻可用的命令、内容给出的动态下级页、本页页名、
/// 是否关注任务变化，以及命令上下文。命令按页给出，交付完成后不再可用的命令随重载自然消失。
/// 页面 ViewModel 只表达页面形态与已备好的内容段，任务与执行快照只经命令上下文进入命令端口。</summary>
/// <param name="View">页面的形态与内容。</param>
internal sealed record PageDocument(PageViewModel View)
{
    /// <summary>该页此刻可用的命令，按菜单顺序。</summary>
    public IReadOnlyList<PageCommand> Commands { get; init; } = [];

    /// <summary>内容给出的动态下级页，按声明顺序。</summary>
    public IReadOnlyList<PageDescriptor> Children { get; init; } = [];

    /// <summary>内容给出的本页页名，为空时沿用页面描述的名字。</summary>
    public string? Name { get; init; }

    /// <summary>该页是否关注任务变化：任务变化到达时按正在展示的任务判断是否重读。</summary>
    public bool WatchesTaskChanges { get; init; }

    /// <summary>该页命令的上下文。</summary>
    public PageCommandContext Context { get; init; } = new();

    /// <summary>只有只读文本的一页：没有命令，也没有下级页与展示快照。</summary>
    /// <param name="lines">只读内容行。</param>
    /// <param name="key">文本段的稳定标识，没有时为空。</param>
    public static PageDocument Text(IReadOnlyList<PageLine> lines, string? key = null) =>
        new(new PageViewModel.BlockPage(
            [new PageSegment.Text(lines) { Key = key, Focusable = key is { Length: > 0 } }]));
}