using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>菜单项触发的动作。容器只认这几种，不认业务域。</summary>
internal enum PageAction
{
    /// <summary>进入下级页面。</summary>
    Open,

    /// <summary>重读并重绘当前页面。</summary>
    Refresh,

    /// <summary>执行页面给出的一条命令。</summary>
    Command,

    /// <summary>回到上级页面。</summary>
    Back,

    /// <summary>退出界面。</summary>
    Exit,
}

/// <summary>页面上的一项菜单：文案、动作、进入下级页面时的目标页与执行命令时的命令标识。</summary>
/// <param name="Label">菜单文案。</param>
/// <param name="Action">触发的动作。</param>
/// <param name="Target">进入下级页面时的目标页，其他动作为空。</param>
/// <param name="Command">执行命令时的命令标识，其他动作为空。</param>
internal sealed record PageMenuItem(
    string Label,
    PageAction Action,
    PageDescriptor? Target = null,
    PageCommandKind? Command = null)
{
    /// <summary>一条页面命令的菜单项，文案取命令自身。</summary>
    /// <param name="command">页面给出的命令。</param>
    public static PageMenuItem Of(PageCommand command) =>
        new(command.Label, PageAction.Command, Command: command.Kind);
}