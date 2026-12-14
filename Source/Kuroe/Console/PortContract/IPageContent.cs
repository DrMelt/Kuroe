using Kuroe.Console.Navigation;

namespace Kuroe.Console.PortContract;

/// <summary>页面内容的只读来源：按页面路径给出一页文档，页面标识无法定位时给出提示行，
/// 容器不关心内容从哪来，也不关心内容属于哪个业务域。</summary>
internal interface IPageContent
{
    /// <summary>取该页面的一页文档。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    PageDocument Read(PagePath path);

    /// <summary>异步取该页面的一页文档，默认退回同步读取。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    /// <param name="cancellationToken">取消标记。</param>
    Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default) =>
        Task.FromResult(Read(path));
}