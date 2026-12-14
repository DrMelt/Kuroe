using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console.Navigation;

/// <summary>页面导航：进入下级即读一次文档并重绘，刷新重读并重绘，返回弹栈还原上级标题并清理离开页的页名。
/// 它只认页面描述与内容来源，不认业务域；下级页既可以是页面描述里的静态页，也可以是内容来源给出的动态页，
/// 本帧标题可用内容给出的页名刷新。内容读取走异步接口，读取失败转为错误段。页面文档整份保存，
/// 任务与执行快照只留在文档的命令上下文里，由控制器交给命令端口。</summary>
/// <param name="content">页面内容的只读来源。</param>
/// <param name="root">主菜单页面。</param>
internal sealed class PageNavigator(IPageContent content, PageDescriptor root)
{
    private readonly List<PageDescriptor> _stack = [root];
    private readonly Dictionary<PageDescriptor, string> _names = [];

    /// <summary>内容读取次数，每进入或刷新一次加一。</summary>
    public int Reads { get; private set; }

    /// <summary>当前页面。</summary>
    public PageDescriptor Current => _stack[^1];

    /// <summary>当前页面的帧标题，内容给出页名时取内容，否则取页面描述。</summary>
    public string CurrentName => _names.TryGetValue(Current, out string? name) ? name : Current.Name;

    /// <summary>当前页面的层级路径，末级标题取本帧标题。</summary>
    public PagePath Path => BuildPath();

    /// <summary>当前页面的文档，尚未读取时为空。</summary>
    public PageDocument? Document { get; private set; }

    /// <summary>当前页面的页面 ViewModel，尚未读取时为空。</summary>
    public PageViewModel? View => Document?.View;

    /// <summary>当前页面是否关注任务变化。</summary>
    public bool WatchesTaskChanges => Document?.WatchesTaskChanges ?? false;

    /// <summary>当前页面此刻可用的命令。</summary>
    public IReadOnlyList<PageCommand> Commands => Document?.Commands ?? [];

    /// <summary>当前页面此刻的下级页，静态下级页在前，内容给出的动态下级页在后。</summary>
    public IReadOnlyList<PageDescriptor> Children { get; private set; } = [];

    /// <summary>当前页面的命令上下文，任务与执行快照只留在这一处。</summary>
    public PageCommandContext Context => Document?.Context ?? new PageCommandContext();

    /// <summary>当前页面正在展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task => Document?.Context.Task;

    /// <summary>当前页面正在展示的执行快照，没有时为空。</summary>
    public ExecutionSnapshot? Execution => Document?.Context.Execution;

    /// <summary>当前页面的菜单项，页面段已经承担的打开目标不再重复列出。</summary>
    public IReadOnlyList<PageMenuItem> Menu => PageMenu.Of(Current, Children, Commands, SegmentTargets());

    /// <summary>进入下级页面：压栈后立即读取文档。</summary>
    public void Enter(PageDescriptor page) => EnterAsync(page).GetAwaiter().GetResult();

    /// <summary>异步进入下级页面。</summary>
    /// <param name="page">目标页面。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task EnterAsync(PageDescriptor page, CancellationToken cancellationToken = default)
    {
        _stack.Add(page);
        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>刷新当前页面：重读文档。</summary>
    public void Refresh() => RefreshAsync().GetAwaiter().GetResult();

    /// <summary>异步刷新当前页面。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task RefreshAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);

    /// <summary>返回上级页面：弹栈后重读上级文档，已在主菜单时保持不变。</summary>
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

    /// <summary>首个页面也要有一次文档与标题。</summary>
    public void Start() => StartAsync().GetAwaiter().GetResult();

    /// <summary>异步读取首个页面。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task StartAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        Reads++;

        PageDocument document;
        try
        {
            document = await content.ReadAsync(Path, cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Document = PageFallbacks.ReadFailure(ex.Message);
            Children = [];
            _names.Remove(Current);

            return;
        }

        Document = document;
        Children = [.. Current.Children, .. document.Children];
        if (document.Name is { Length: > 0 } name)
        {
            _names[Current] = name;
        }
        else
        {
            _names.Remove(Current);
        }
    }

    /// <summary>页面段承担的打开目标标识集合：条目、表格行与树节点都算。</summary>
    private HashSet<string> SegmentTargets()
    {
        HashSet<string> targets = new(StringComparer.Ordinal);
        foreach (PageRowAction action in Segments().SelectMany(segment => segment.Actions))
        {
            if (action is { Action: PageAction.Open, Target: { } target })
            {
                targets.Add(target.Key);
            }
        }

        return targets;
    }

    /// <summary>当前页面 ViewModel 里的段序列，对话页面与尚未读取时为空。</summary>
    private IReadOnlyList<PageSegment> Segments() => View switch
    {
        PageViewModel.BlockPage block => block.Segments,
        PageViewModel.FormPage form => form.Segments,
        _ => [],
    };

    /// <summary>按栈内页面构造路径：各级取该帧标题，末级标题随内容刷新。</summary>
    private PagePath BuildPath()
    {
        PagePath path = PagePath.Empty;

        return _stack.Aggregate(path, (current, page) => current.Append(SegmentOf(page)));
    }

    /// <summary>一帧的标识与标题：标识取页面描述的标识，标题取该帧标题。</summary>
    private PagePathSegment SegmentOf(PageDescriptor page) =>
        new(page.Key, _names.TryGetValue(page, out string? name) ? name : page.Name);
}