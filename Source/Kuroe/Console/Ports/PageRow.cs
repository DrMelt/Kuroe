using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Ports;

/// <summary>页面正文的一行：文本、色调与可选动作。区块标题、提示与只读详情没有动作；
/// 列表项携带动作后可以由界面直接激活，不再依赖操作列表的入口。</summary>
/// <param name="Text">行文本。</param>
/// <param name="Tone">呈现色调。</param>
/// <param name="Action">该行的动作，没有时为只读行。</param>
internal sealed record PageRow(string Text, Tone Tone, PageRowAction? Action = null)
{
    /// <summary>把只读内容行转成没有动作的页面行。</summary>
    /// <param name="line">内容行。</param>
    public static PageRow From(ContentLine line) => new(line.Text, line.Tone);

    /// <summary>没有动作的页面行。</summary>
    /// <param name="text">行文本。</param>
    /// <param name="tone">呈现色调。</param>
    public static PageRow Plain(string text, Tone tone) => new(text, tone);

    /// <summary>打开目标页的一行。</summary>
    /// <param name="text">行文本。</param>
    /// <param name="tone">呈现色调。</param>
    /// <param name="target">目标页。</param>
    public static PageRow Open(string text, Tone tone, PageDescriptor target) =>
        new(text, tone, PageRowAction.Open(target));

    /// <summary>执行一条页面命令的一行。</summary>
    /// <param name="text">行文本。</param>
    /// <param name="tone">呈现色调。</param>
    /// <param name="command">页面命令。</param>
    /// <param name="afterRoot">命令完成后进入的主菜单入口，没有后续导航时为空。</param>
    public static PageRow Command(
        string text,
        Tone tone,
        PageCommand command,
        string? afterRoot = null) =>
        new(text, tone, PageRowAction.Run(command, afterRoot));

    /// <summary>转回只读内容行，供通知与旧展示路径使用。</summary>
    public ContentLine ToLine() => new(Text, Tone);
}

/// <summary>行的动作：打开目标页或执行页面命令。刷新、返回与退出不作为正文行动作。</summary>
/// <param name="Action">动作种类，取打开或执行命令。</param>
/// <param name="Target">打开目标页时的目标，其他动作为空。</param>
/// <param name="Command">执行命令时的命令，其他动作为空。</param>
/// <param name="AfterRoot">命令完成后进入的主菜单入口，没有后续导航时为空。</param>
internal sealed record PageRowAction(
    PageAction Action,
    PageDescriptor? Target = null,
    PageCommand? Command = null,
    string? AfterRoot = null)
{
    /// <summary>打开目标页的动作。</summary>
    /// <param name="target">目标页。</param>
    public static PageRowAction Open(PageDescriptor target) => new(PageAction.Open, target);

    /// <summary>执行页面命令的动作。</summary>
    /// <param name="command">页面命令。</param>
    /// <param name="afterRoot">命令完成后进入的主菜单入口，没有后续导航时为空。</param>
    public static PageRowAction Run(PageCommand command, string? afterRoot = null) =>
        new(PageAction.Command, Command: command, AfterRoot: afterRoot);
}