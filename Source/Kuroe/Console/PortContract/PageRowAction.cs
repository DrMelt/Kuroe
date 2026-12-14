using Kuroe.Console.Navigation;

namespace Kuroe.Console.PortContract;

/// <summary>块携带的动作：打开目标页或执行页面命令。刷新、返回与退出不作为块动作。
/// 可挂载的载体是清单条目、表格行与树节点，会话项复用同一类型。</summary>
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