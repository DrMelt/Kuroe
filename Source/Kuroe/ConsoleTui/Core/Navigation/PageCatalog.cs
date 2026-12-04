using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>主菜单的页面描述：七个入口，助手与任务的下级页由内容来源按层级给出，
/// 工具页在此声明为只读。其余下级页一律由内容来源动态给出，容器不关心内容属于哪个业务域。</summary>
internal static class PageCatalog
{
    /// <summary>主菜单及其下级页面。只读页只有刷新与返回两项。</summary>
    public static PageDescriptor Root() => new(
        PageNames.Root,
        [
            new PageDescriptor(PageNames.Assistant, []),
            new PageDescriptor(PageNames.Tasks, []),
            new PageDescriptor(PageNames.Flows, []),
            new PageDescriptor(PageNames.Tools, []) { ReadOnly = true },
            new PageDescriptor(PageNames.Catalog, []),
            new PageDescriptor(PageNames.Settings, []),
        ])
    {
        IsRoot = true,
    };
}