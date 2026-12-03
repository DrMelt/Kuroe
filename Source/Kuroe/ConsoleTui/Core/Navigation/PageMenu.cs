using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>页面菜单的构成：只读页只有刷新与返回，主菜单列下级页面并以退出收尾，其余页面列下级页面后给刷新与返回。</summary>
internal static class PageMenu
{
    /// <summary>该页面的菜单项，按显示顺序。</summary>
    public static IReadOnlyList<PageMenuItem> Of(PageDescriptor page)
    {
        List<PageMenuItem> items = [];
        if (!page.ReadOnly)
        {
            items.AddRange(page.Children.Select(child => new PageMenuItem(child.Name, PageAction.Open, child)));
        }

        items.Add(new PageMenuItem(PageNames.Refresh, PageAction.Refresh));

        if (page.IsRoot)
        {
            items.Add(new PageMenuItem(PageNames.Exit, PageAction.Exit));
        }
        else
        {
            items.Add(new PageMenuItem(PageNames.Back, PageAction.Back));
        }

        return items;
    }
}