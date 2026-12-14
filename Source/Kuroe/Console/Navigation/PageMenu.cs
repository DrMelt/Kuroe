using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Navigation;

/// <summary>页面菜单的构成：正文行已经承担的打开目标不再重复列出；只读页只有刷新与返回，
/// 主菜单以退出收尾且不给刷新（首屏横幅只用一次，刷新只会重绘出空正文），其余页面列未被正文行承担的下级页、
/// 刷新与该页给出的命令，再以返回收尾。命令项排在刷新之后、返回之前。</summary>
internal static class PageMenu
{
    /// <summary>该页面的菜单项，按显示顺序。</summary>
    /// <param name="page">页面描述。</param>
    /// <param name="children">该页此刻的下级页面，静态下级页与内容给出的动态下级页合在一起。</param>
    /// <param name="commands">该页此刻可用的命令，只读页不列。</param>
    /// <param name="rowTargets">已由正文行承担的打开目标，菜单不再重复列出。</param>
    public static IReadOnlyList<PageMenuItem> Of(
        PageDescriptor page,
        IReadOnlyList<PageDescriptor> children,
        IReadOnlyList<PageCommand> commands,
        IReadOnlySet<string>? rowTargets = null)
    {
        List<PageMenuItem> items = [];
        if (!page.ReadOnly)
        {
            items.AddRange(children
                .Where(child => rowTargets?.Contains(child.Key) != true)
                .Select(child => new PageMenuItem(child.Name, PageAction.Open, child)));
        }

        if (!page.IsRoot)
        {
            items.Add(new PageMenuItem(PageNames.Refresh, PageAction.Refresh));
        }

        if (!page.ReadOnly)
        {
            items.AddRange(commands.Select(PageMenuItem.Of));
        }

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