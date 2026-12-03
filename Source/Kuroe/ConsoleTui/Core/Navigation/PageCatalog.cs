using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>全屏页面的层级：进入即压栈，返回弹栈还原上级，标题始终按栈内路径给出。</summary>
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