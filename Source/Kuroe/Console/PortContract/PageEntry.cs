using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>一个条目：可选稳定标识、文本、色调与可选动作。带稳定标识的条目在刷新后按标识复原选中项。
/// 提示与只读详情没有动作；条目携带动作后可以由界面直接激活，会话项复用同一形状。</summary>
/// <param name="Key">稳定标识，没有时为空。</param>
/// <param name="Text">条目文本。</param>
/// <param name="Tone">呈现色调。</param>
/// <param name="Action">条目的动作，没有时为只读条目。</param>
internal sealed record PageEntry(string? Key, string Text, Tone Tone, PageRowAction? Action = null)
{
    /// <summary>把一行文本转成没有动作的条目。</summary>
    /// <param name="line">行文本。</param>
    public static PageEntry From(PageLine line) => new(null, line.Text, line.Tone);

    /// <summary>没有动作的条目。</summary>
    /// <param name="text">条目文本。</param>
    /// <param name="tone">呈现色调。</param>
    public static PageEntry Plain(string text, Tone tone) => new(null, text, tone);

    /// <summary>打开目标页的条目，稳定标识取目标页的标识。</summary>
    /// <param name="text">条目文本。</param>
    /// <param name="tone">呈现色调。</param>
    /// <param name="target">目标页。</param>
    public static PageEntry Open(string text, Tone tone, PageDescriptor target) =>
        new(target.Key, text, tone, PageRowAction.Open(target));

    /// <summary>执行一条页面命令的条目。</summary>
    /// <param name="text">条目文本。</param>
    /// <param name="tone">呈现色调。</param>
    /// <param name="command">页面命令。</param>
    /// <param name="afterRoot">命令完成后进入的主菜单入口，没有后续导航时为空。</param>
    public static PageEntry Command(
        string text,
        Tone tone,
        PageCommand command,
        string? afterRoot = null) =>
        new(null, text, tone, PageRowAction.Run(command, afterRoot));
}