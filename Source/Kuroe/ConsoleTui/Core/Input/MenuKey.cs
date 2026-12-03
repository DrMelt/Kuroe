namespace Kuroe.ConsoleTui.Input;

/// <summary>菜单与输入框认得的按键。界面库的键事件由适配器折成它。</summary>
internal enum MenuKey
{
    /// <summary>上移一项。</summary>
    Up,

    /// <summary>下移一项。</summary>
    Down,

    /// <summary>上翻一页。</summary>
    PageUp,

    /// <summary>下翻一页。</summary>
    PageDown,

    /// <summary>移到首项。</summary>
    Home,

    /// <summary>移到末项。</summary>
    End,

    /// <summary>选中当前项。</summary>
    Enter,

    /// <summary>取消并返回取消项。</summary>
    Escape,
}