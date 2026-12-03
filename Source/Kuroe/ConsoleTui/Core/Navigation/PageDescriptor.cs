namespace Kuroe.ConsoleTui.Navigation;

/// <summary>一个页面的描述：名字、是否只读与下级页面。容器只认识这些，不关心内容属于哪个业务域。</summary>
/// <param name="Name">页面名，取同一常量表的文案。</param>
/// <param name="Children">下级页面，按声明顺序。</param>
internal sealed record PageDescriptor(string Name, IReadOnlyList<PageDescriptor> Children)
{
    /// <summary>只有刷新与返回两项菜单的页面。</summary>
    public bool ReadOnly { get; init; }

    /// <summary>入口是否为主菜单：主菜单不返回上级，改为退出。</summary>
    public bool IsRoot { get; init; }
}