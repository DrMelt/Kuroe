namespace Kuroe.ConsoleTui.Navigation;

/// <summary>一个页面的描述：页面标识、名字、是否只读与下级页面。容器只认识这些，不关心内容属于哪个业务域。
/// 内容来源给出的动态下级页同样用它表达，标识用于让内容来源定位该页。</summary>
/// <param name="Key">页面标识，内容来源据此定位页面。</param>
/// <param name="Name">页面名，取同一常量表或内容给出的文案。</param>
/// <param name="Children">下级页面，按声明顺序。</param>
internal sealed record PageDescriptor(string Key, string Name, IReadOnlyList<PageDescriptor> Children)
{
    /// <summary>标识与名字相同的页面。</summary>
    /// <param name="name">页面名，同时作为标识。</param>
    /// <param name="children">下级页面。</param>
    public PageDescriptor(string name, IReadOnlyList<PageDescriptor> children)
        : this(name, name, children)
    {
    }

    /// <summary>只有刷新与返回两项菜单的页面。</summary>
    public bool ReadOnly { get; init; }

    /// <summary>入口是否为主菜单：主菜单不返回上级，改为退出。</summary>
    public bool IsRoot { get; init; }
}