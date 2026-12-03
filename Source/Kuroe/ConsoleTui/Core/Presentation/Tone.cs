namespace Kuroe.ConsoleTui.Presentation;

/// <summary>呈现语义：内容按含义取色调，色调不含界面库类型，由适配器转成实际颜色。
/// 键名与执行中同色，层级由页面标题、区块、菜单与输入四档区分。</summary>
internal enum Tone
{
    /// <summary>正文。</summary>
    Normal,

    /// <summary>完成与成功。</summary>
    Success,

    /// <summary>执行中。</summary>
    Running,

    /// <summary>警告与等待。</summary>
    Warning,

    /// <summary>失败与错误。</summary>
    Error,

    /// <summary>用法、指引与次要信息。</summary>
    Hint,

    /// <summary>栅格首列的命令名与键名。</summary>
    Key,

    /// <summary>页面标题。</summary>
    Page,

    /// <summary>区块标题。</summary>
    Section,

    /// <summary>菜单项。</summary>
    Menu,

    /// <summary>输入项标签。</summary>
    Input,
}