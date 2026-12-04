using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>主菜单的页面描述：入口项，下级页在第一批中只有任务页给出静态描述，
/// 助手、流程、工具、模型与提供商与设置的页面内容在后续拆分项接入。</summary>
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