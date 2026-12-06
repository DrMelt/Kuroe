using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Navigation;

/// <summary>页面导航：进入下级即读一次内容并重绘，刷新重读并重绘，返回弹栈还原上级标题并清理离开页的页名。
/// 它只认页面描述与内容来源，不认业务域；下级页既可以是页面描述里的静态页，也可以是内容来源给出的动态页，
/// 本帧标题可用内容给出的页名刷新。内容读取走异步接口，读取失败转为错误块。</summary>
/// <param name="content">页面内容来源。</param>
/// <param name="root">主菜单页面。</param>
internal sealed class PageNavigator(IPageContent content, PageDescriptor root)
{
    private readonly List<PageDescriptor> _stack = [root];
    private readonly Dictionary<PageDescriptor, string> _names = [];
    private IReadOnlyList<IPageBlock> _main = [];
    private IReadOnlyList<IPageBlock> _detail = [];
    private IReadOnlyList<PageCommand> _commands = [];
    private IReadOnlyList<PageDescriptor> _children = [];
    private PageChat? _chat;
    private bool _watchesTaskChanges;

    /// <summary>内容读取次数，每进入或刷新一次加一。</summary>
    public int Reads { get; private set; }

    /// <summary>当前页面。</summary>
    public PageDescriptor Current => _stack[^1];

    /// <summary>当前页面的帧标题，内容给出页名时取内容，否则取页面描述。</summary>
    public string CurrentName => _names.TryGetValue(Current, out string? name) ? name : Current.Name;

    /// <summary>当前页面的层级路径，末级标题取本帧标题。</summary>
    public PagePath Path => BuildPath();

    /// <summary>当前页面主内容的块序列。</summary>
    public IReadOnlyList<IPageBlock> Main => _main;

    /// <summary>当前页面详情区的块序列，没有详情区时为空。</summary>
    public IReadOnlyList<IPageBlock> Detail => _detail;

    /// <summary>当前页面的对话工作区，没有时为空。</summary>
    public PageChat? Chat => _chat;

    /// <summary>当前页面是否关注任务变化。</summary>
    public bool WatchesTaskChanges => _watchesTaskChanges;

    /// <summary>当前页面此刻可用的命令。</summary>
    public IReadOnlyList<PageCommand> Commands => _commands;

    /// <summary>当前页面此刻的下级页，静态下级页在前，内容给出的动态下级页在后。</summary>
    public IReadOnlyList<PageDescriptor> Children => _children;

    /// <summary>当前页面正在展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task { get; private set; }

    /// <summary>当前页面正在展示的执行快照，没有时为空。</summary>
    public ExecutionSnapshot? Execution { get; private set; }

    /// <summary>内容给出的初始焦点，没有时为空。</summary>
    public PageFocus? Focus { get; private set; }

    /// <summary>当前页面的菜单项，块已经承担的打开目标不再重复列出。</summary>
    public IReadOnlyList<PageMenuItem> Menu => PageMenu.Of(Current, Children, Commands, BlockTargets());

    /// <summary>进入下级页面：压栈后立即读取内容。</summary>
    public void Enter(PageDescriptor page) => EnterAsync(page).GetAwaiter().GetResult();

    /// <summary>异步进入下级页面。</summary>
    /// <param name="page">目标页面。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task EnterAsync(PageDescriptor page, CancellationToken cancellationToken = default)
    {
        _stack.Add(page);
        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>刷新当前页面：重读内容。</summary>
    public void Refresh() => RefreshAsync().GetAwaiter().GetResult();

    /// <summary>异步刷新当前页面。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task RefreshAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);

    /// <summary>返回上级页面：弹栈后重读上级内容，已在主菜单时保持不变。</summary>
    public void Back() => BackAsync().GetAwaiter().GetResult();

    /// <summary>异步返回上级页面。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task BackAsync(CancellationToken cancellationToken = default) =>
        BackAsync(1, cancellationToken);

    /// <summary>异步返回指定层数的上级页面，一次移除后重读目标页，越过主菜单时停在主菜单。</summary>
    /// <param name="levels">返回的层数，至少一层。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task BackAsync(int levels, CancellationToken cancellationToken = default)
    {
        if (Current.IsRoot)
        {
            return;
        }

        int remaining = Math.Max(1, levels);
        while (remaining > 0 && !Current.IsRoot)
        {
            PageDescriptor leaving = _stack[^1];
            _stack.RemoveAt(_stack.Count - 1);
            _names.Remove(leaving);
            remaining--;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>不改变层级路径地重读当前页面，命令执行后回到原页面时调用。</summary>
    public void Reload() => ReloadAsync().GetAwaiter().GetResult();

    /// <summary>异步重读当前页面。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task ReloadAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);

    /// <summary>按菜单项推进导航。返回是否退出界面。</summary>
    public bool Apply(PageMenuItem item) => ApplyAsync(item).GetAwaiter().GetResult();

    /// <summary>异步按菜单项推进导航。</summary>
    /// <param name="item">菜单项。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<bool> ApplyAsync(PageMenuItem item, CancellationToken cancellationToken = default)
    {
        switch (item.Action)
        {
            case PageAction.Open when item.Target is { } target:
                await EnterAsync(target, cancellationToken).ConfigureAwait(true);

                return false;

            case PageAction.Refresh:
                await LoadAsync(cancellationToken).ConfigureAwait(true);

                return false;

            case PageAction.Back:
                await BackAsync(cancellationToken).ConfigureAwait(true);

                return false;

            case PageAction.Exit:
                return true;

            default:
                return false;
        }
    }

    /// <summary>首个页面也要有一次内容与标题。</summary>
    public void Start() => StartAsync().GetAwaiter().GetResult();

    /// <summary>异步读取首个页面。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task StartAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        Reads++;

        PageView view;
        try
        {
            view = await content.ReadAsync(Path, cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            PageView failure = PageFallbacks.ReadFailure(ex.Message);
            _main = failure.Main;
            _detail = [];
            _commands = [];
            _children = [];
            _chat = null;
            Focus = null;
            Task = null;
            Execution = null;
            _watchesTaskChanges = false;
            _names.Remove(Current);

            return;
        }

        _main = view.Main;
        _detail = view.Detail;
        _commands = view.Commands;
        _children = [.. Current.Children, .. view.Children];
        _chat = view.Chat;
        Focus = view.Focus;
        Task = view.Task;
        Execution = view.Execution;
        _watchesTaskChanges = view.WatchesTaskChanges;
        if (view.Name is { Length: > 0 } name)
        {
            _names[Current] = name;
        }
        else
        {
            _names.Remove(Current);
        }
    }

    /// <summary>两区块承担的打开目标标识集合：清单条目、表格行与树节点都算。</summary>
    private HashSet<string> BlockTargets()
    {
        HashSet<string> targets = new(StringComparer.Ordinal);
        foreach (IPageBlock block in _main.Concat(_detail))
        {
            foreach (PageRowAction action in block.Actions)
            {
                if (action is { Action: PageAction.Open, Target: { } target })
                {
                    targets.Add(target.Key);
                }
            }
        }

        return targets;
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