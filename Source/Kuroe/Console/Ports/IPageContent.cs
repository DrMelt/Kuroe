using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Ports;

/// <summary>页面内容的一行：文本与色调。内容来源只给行，渲染由界面决定。</summary>
internal sealed record ContentLine(string Text, Tone Tone);

/// <summary>页面内容来源：按页面路径给出一页，含正文行，另可带该页此刻可用的命令、正在展示的任务与执行快照、
/// 内容给出的动态下级页与本页页名。页面尚未接入时给出提示行，容器不关心内容从哪来。</summary>
internal interface IPageContent
{
    /// <summary>取该页面的一页内容。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    PageView Read(PagePath path);

    /// <summary>异步取该页面的一页内容，默认退回同步读取。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    /// <param name="cancellationToken">取消标记。</param>
    Task<PageView> ReadAsync(PagePath path, CancellationToken cancellationToken = default) =>
        Task.FromResult(Read(path));
}