using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.ConsoleTui.Navigation;

/// <summary>页面导航：进入下级即读一次内容并重绘，刷新重读并重绘，返回弹栈还原上级标题。
/// 它只认页面描述与内容来源，不认业务域；下级页既可以是页面描述里的静态页，也可以是内容来源给出的动态页，
/// 本帧标题可用内容给出的页名刷新。</summary>
/// <param name="content">页面内容来源。</param>
/// <param name="root">主菜单页面。</param>
internal sealed class PageNavigator(IPageContent content, PageDescriptor root)
{
    private readonly List<PageDescriptor> _stack = [root];
    private readonly Dictionary<PageDescriptor, string> _names = [];
    private IReadOnlyList<ContentLine> _lines = [];
    private IReadOnlyList<PageCommand> _commands = [];
    private IReadOnlyList<PageDescriptor> _children = [];

    /// <summary>内容读取次数，每进入或刷新一次加一。</summary>
    public int Reads { get; private set; }

    /// <summary>当前页面。</summary>
    public PageDescriptor Current => _stack[^1];

    /// <summary>当前页面的帧标题，内容给出页名时取内容，否则取页面描述。</summary>
    public string CurrentName => _names.TryGetValue(Current, out string? name) ? name : Current.Name;

    /// <summary>当前页面的层级路径，末级标题取本帧标题。</summary>
    public PagePath Path => BuildPath();

    /// <summary>当前页面的正文行。</summary>
    public IReadOnlyList<ContentLine> Lines => _lines;

    /// <summary>当前页面此刻可用的命令。</summary>
    public IReadOnlyList<PageCommand> Commands => _commands;

    /// <summary>当前页面此刻的下级页，静态下级页在前，内容给出的动态下级页在后。</summary>
    public IReadOnlyList<PageDescriptor> Children => _children;

    /// <summary>当前页面正在展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task { get; private set; }

    /// <summary>当前页面正在展示的执行快照，没有时为空。</summary>
    public ExecutionSnapshot? Execution { get; private set; }

    /// <summary>当前页面的菜单项。</summary>
    public IReadOnlyList<PageMenuItem> Menu => PageMenu.Of(Current, Children, Commands);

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
        _lines = view.Lines;
        _commands = view.Commands;
        _children = [.. Current.Children, .. view.Children];
        Task = view.Task;
        Execution = view.Execution;
        if (view.Name is { Length: > 0 } name)
        {
            _names[Current] = name;
        }
        else
        {
            _names.Remove(Current);
        }
    }

    /// <summary>按栈内页面构造路径：各级取该帧标题，末级标题随内容刷新。</summary>
    private PagePath BuildPath()
    {
        PagePath path = PagePath.Empty;

        return _stack.Aggregate(path, (current, page) => current.Append(SegmentOf(page)));
    }

    /// <summary>一帧的标识与标题：标识取页面描述的标识，标题取该帧标题。</summary>
    private PageSegment SegmentOf(PageDescriptor page) =>
        new(page.Key, _names.TryGetValue(page, out string? name) ? name : page.Name);
}