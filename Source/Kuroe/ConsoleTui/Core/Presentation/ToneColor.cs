namespace Kuroe.ConsoleTui.Presentation;

/// <summary>色调对应的终端颜色名。取终端十六色的语义名，界面适配器再转成界面库颜色。</summary>
internal enum ToneColor
{
    /// <summary>终端默认前景色。</summary>
    Default,

    /// <summary>完成。</summary>
    Green,

    /// <summary>执行中与键名。</summary>
    Blue,

    /// <summary>警告与等待。</summary>
    Yellow,

    /// <summary>失败。</summary>
    Red,

    /// <summary>次要信息。</summary>
    Grey,

    /// <summary>页面标题。</summary>
    Aqua,

    /// <summary>区块标题。</summary>
    White,

    /// <summary>菜单项。</summary>
    Magenta,

    /// <summary>输入项标签。</summary>
    Cyan,
}