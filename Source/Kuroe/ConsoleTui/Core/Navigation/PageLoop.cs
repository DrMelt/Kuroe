using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>页面的交互轮次：给出菜单、推进导航、动作后重绘，每轮按到达顺序冲刷一行通知，
/// 退出前的剩余通知由 <see cref="Drain"/> 一次冲刷完毕。
/// 判定不依赖界面库，交互经端口注入，重绘与退出经回调交给界面。</summary>
/// <param name="content">页面内容来源。</param>
/// <param name="interaction">交互端口。</param>
/// <param name="notices">通知队列。</param>
internal sealed class PageLoop(IPageContent content, IInteractionPort interaction, NoticeQueue notices)
{
    private readonly PageNavigator _navigator = new(content, PageCatalog.Root());

    /// <summary>导航器，供界面读取当前标题与正文。</summary>
    public PageNavigator Navigator => _navigator;

    /// <summary>进入主菜单并读一次内容。</summary>
    public void Start() => _navigator.Start();

    /// <summary>给出一次菜单并推进导航。返回是否退出界面；<paramref name="redraw"/> 在页面变化后调用。
    /// Esc 在主菜单等同退出，在其余页面等同返回上级。</summary>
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
            exit = _navigator.Current.IsRoot;
            if (!exit)
            {
                _navigator.Back();
            }
        }
        else
        {
            exit = _navigator.Apply(menu[picked.Value]);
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
}