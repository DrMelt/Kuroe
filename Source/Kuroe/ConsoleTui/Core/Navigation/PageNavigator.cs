using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>页面导航：进入下级即读一次内容并重绘，刷新重读并重绘，返回弹栈还原上级标题。
/// 它只认页面描述与内容来源，不认业务域。</summary>
/// <param name="content">页面内容来源。</param>
/// <param name="root">主菜单页面。</param>
internal sealed class PageNavigator(IPageContent content, PageDescriptor root)
{
    private readonly List<PageDescriptor> _stack = [root];
    private readonly List<ContentLine> _lines = [];
    private readonly List<PageCommand> _commands = [];

    /// <summary>内容读取次数，每进入或刷新一次加一。</summary>
    public int Reads { get; private set; }

    /// <summary>当前页面。</summary>
    public PageDescriptor Current => _stack[^1];

    /// <summary>当前页面的层级路径。</summary>
    public PagePath Path => BuildPath();

    /// <summary>当前页面的正文行。</summary>
    public IReadOnlyList<ContentLine> Lines => _lines;

    /// <summary>当前页面此刻可用的命令。</summary>
    public IReadOnlyList<PageCommand> Commands => _commands;

    /// <summary>当前页面正在展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task { get; private set; }

    /// <summary>当前页面的菜单项。</summary>
    public IReadOnlyList<PageMenuItem> Menu => PageMenu.Of(Current, Commands);

    /// <summary>进入下级页面：压栈后立即读取内容。</summary>
    public void Enter(PageDescriptor page)
    {
        _stack.Add(page);
        Load();
    }

    /// <summary>刷新当前页面：重读内容。</summary>
    public void Refresh() => Load();

    /// <summary>返回上级页面：弹栈后重读上级内容，已在主菜单时保持不变。</summary>
    public void Back()
    {
        if (Current.IsRoot)
        {
            return;
        }

        _stack.RemoveAt(_stack.Count - 1);
        Load();
    }

    /// <summary>不改变层级路径地重读当前页面，命令执行后回到原页面时调用。</summary>
    public void Reload() => Load();

    /// <summary>按菜单项推进导航。返回是否退出界面。</summary>
    public bool Apply(PageMenuItem item)
    {
        switch (item.Action)
        {
            case PageAction.Open when item.Target is { } target:
                Enter(target);

                return false;

            case PageAction.Refresh:
                Load();

                return false;

            case PageAction.Back:
                Back();

                return false;

            case PageAction.Exit:
                return true;

            default:
                return false;
        }
    }

    /// <summary>首个页面也要有一次内容与标题。</summary>
    public void Start() => Load();

    private void Load()
    {
        Reads++;
        PageView view = content.Read(Path);
        _lines.Clear();
        _lines.AddRange(view.Lines);
        _commands.Clear();
        _commands.AddRange(view.Commands);
        Task = view.Task;
    }

    private PagePath BuildPath()
    {
        PagePath path = PagePath.Empty;

        return _stack.Aggregate(path, (current, page) => current.Append(page.Name));
    }
}