using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>页面的交互轮次：给出菜单、推进导航、动作后重绘，每轮按到达顺序冲刷一行通知，
/// 退出前的剩余通知由 <see cref="Drain"/> 一次冲刷完毕。
/// 命中命令即把当前页面路径、命令标识与该页正在展示的任务与执行快照交给执行端口，返回后重载当前页并整页重绘，
/// 层级路径与所在页保持不变。
/// 判定不依赖界面库，交互经端口注入，重绘与退出经回调交给界面。</summary>
/// <param name="content">页面内容来源。</param>
/// <param name="interaction">交互端口。</param>
/// <param name="notices">通知队列。</param>
/// <param name="commands">页命令的执行端口。</param>
internal sealed class PageLoop(
    IPageContent content,
    IInteractionPort interaction,
    NoticeQueue notices,
    IPageCommandPort commands)
{
    private readonly PageNavigator _navigator = new(content, PageCatalog.Root());

    /// <summary>导航器，供界面读取当前标题、正文与命令。</summary>
    public PageNavigator Navigator => _navigator;

    /// <summary>进入主菜单并读一次内容。</summary>
    public void Start() => _navigator.Start();

    /// <summary>给出一次菜单并推进导航。返回是否退出界面；<paramref name="redraw"/> 在页面变化后调用。
    /// Esc 在主菜单等同退出，在其余页面等同返回上级；退出前的再次确认默认停在返回主菜单的选项。</summary>
    public bool Step(Action redraw)
    {
        IReadOnlyList<PageMenuItem> menu = _navigator.Menu;
        MenuChoice<int> picked = interaction.Choose(
            PageNames.Select,
            [.. Enumerable.Range(0, menu.Count)],
            index => menu[index].Label,
            menu.Count - 1);

        bool exit;
        if (picked.Canceled)
        {
            exit = _navigator.Current.IsRoot && ConfirmedExit();
            if (!exit && !_navigator.Current.IsRoot)
            {
                _navigator.Back();
            }
        }
        else
        {
            exit = Advance(menu[picked.Value]);
        }

        notices.FlushOne();
        if (!exit)
        {
            redraw();
        }

        return exit;
    }

    /// <summary>退出前的收尾：剩余排队通知一次冲刷完毕，仍保持到达顺序。</summary>
    public void Drain() => notices.Flush();

    /// <summary>按菜单项推进：退出项先再次确认，命令项交给执行端口后重载当前页，其余按导航动作走。</summary>
    private bool Advance(PageMenuItem item)
    {
        if (item.Action == PageAction.Exit)
        {
            return ConfirmedExit();
        }

        if (item.Action != PageAction.Command)
        {
            return _navigator.Apply(item);
        }

        if (item.Command is { } command)
        {
            commands.Execute(_navigator.Path, command, _navigator.Task, _navigator.Execution);
            _navigator.Reload();
        }

        return false;
    }

    /// <summary>退出前的再次确认，默认停在返回主菜单的选项，只有选中确认项才退出。</summary>
    private bool ConfirmedExit() =>
        interaction.Confirm(PageNames.ConfirmExit, PageNames.ConfirmExitYes, PageNames.ConfirmExitNo);
}