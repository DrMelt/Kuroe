using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Navigation;

/// <summary>页面导航：进入触发内容来源、动作后重绘计数增加、返回回到上级路径、只读页仅两项，
/// 内容给出的动态下级页可进入，返回上级时还原上级标题。</summary>
public sealed class PageNavigatorTests
{
    [Fact(DisplayName = "进入页面触发内容来源并压栈")]
    public void Enter_reads_content_and_pushes_the_path()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();

        Assert.Equal(1, content.Reads);
        Assert.Equal(PageNames.Root, navigator.Path.Title);

        PageDescriptor tasks = navigator.Current.Children.First(child => child.Name == PageNames.Tasks);
        navigator.Enter(tasks);

        Assert.Equal(2, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", navigator.Path.Title);
    }

    [Fact(DisplayName = "异步读取页面内容并更新路径")]
    public async Task StartAsync_reads_content_without_blocking_the_caller()
    {
        AsyncContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());

        await navigator.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, content.Reads);
        Assert.Equal(PageNames.Root, navigator.Path.Title);
    }

    [Fact(DisplayName = "内容读取抛异常时给出错误行并保持页面")]
    public void Content_read_failures_become_an_error_line()
    {
        PageNavigator navigator = new(new ThrowingContent(), PageCatalog.Root());

        navigator.Start();

        Assert.Contains(PageViews.Texts(navigator.Document!), line => line.Tone == Tone.Error);
        Assert.Equal(PageNames.Root, navigator.Path.Title);
    }

    [Fact(DisplayName = "刷新重读内容并增加重绘计数")]
    public void Refresh_reads_content_again()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        int before = navigator.Reads;

        navigator.Refresh();

        Assert.Equal(before + 1, navigator.Reads);
        Assert.Equal(before + 1, content.Reads);
    }

    [Fact(DisplayName = "返回回到上级路径并重读上级内容")]
    public void Back_returns_to_the_parent_path()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children[0]);

        navigator.Back();

        Assert.Equal(PageNames.Root, navigator.Path.Title);
        Assert.Equal(PageNames.Root, navigator.Current.Name);
    }

    [Fact(DisplayName = "一次返回指定层数并只重读目标页")]
    public async Task Back_with_levels_moves_up_and_reads_once()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        await navigator.StartAsync(TestContext.Current.CancellationToken);
        await navigator.EnterAsync(
            navigator.Current.Children.First(child => child.Name == PageNames.Tasks),
            TestContext.Current.CancellationToken);
        await navigator.EnterAsync(
            new PageDescriptor("子页", "子页", []),
            TestContext.Current.CancellationToken);
        int reads = content.Reads;

        await navigator.BackAsync(2, TestContext.Current.CancellationToken);

        Assert.Equal(PageNames.Root, navigator.Current.Name);
        Assert.Equal(reads + 1, content.Reads);
    }

    [Fact(DisplayName = "只读页只有刷新与返回两项")]
    public void Read_only_page_has_only_refresh_and_back()
    {
        PageNavigator navigator = new(new CountingContent(), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.ReadOnly));

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "内容给出的只读页同样只有刷新与返回两项")]
    public void Content_supplied_read_only_pages_have_only_refresh_and_back()
    {
        CountingContent content = new() { Commands = [PageCommand.AnswerPending] };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();

        navigator.Enter(new PageDescriptor("tree:1", PageNames.NodeTree, []) { ReadOnly = true });

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "主菜单列出七个入口并以退出收尾，不给刷新")]
    public void Root_menu_lists_children_and_ends_with_exit()
    {
        PageNavigator navigator = new(new CountingContent(), PageCatalog.Root());
        navigator.Start();

        Assert.Equal(PageNames.Exit, navigator.Menu[^1].Label);
        Assert.Contains(navigator.Menu, item => item.Label == PageNames.Tasks && item.Action == PageAction.Open);
        // 首屏横幅只用一次，主菜单给刷新只会重绘出空正文
        Assert.DoesNotContain(navigator.Menu, item => item.Action == PageAction.Refresh);
    }

    [Fact(DisplayName = "选择退出返回真")]
    public void Exit_item_ends_the_interface()
    {
        PageNavigator navigator = new(new CountingContent(), PageCatalog.Root());
        navigator.Start();

        Assert.True(navigator.Apply(navigator.Menu[^1]));
    }

    [Fact(DisplayName = "重载重读内容且不改动层级路径")]
    public void Reload_reads_again_without_moving_the_path()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tasks));
        int readsBefore = content.Reads;

        navigator.Reload();

        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", navigator.Path.Title);
    }

    [Fact(DisplayName = "内容来源给出的命令、快照与内容块一起换新")]
    public void Content_replaces_lines_commands_and_the_snapshots()
    {
        CountingContent content = new()
        {
            Commands = [PageCommand.ApprovePending],
            Task = TaskSnapshots.Waiting(1, new PendingStepView("节点", PendingStepKind.Approve, null)),
            Execution = TaskSnapshots.Snapshot(7),
        };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();

        Assert.Equal([PageCommand.ApprovePending], navigator.Commands);
        Assert.Equal("节点", Assert.Single(navigator.Task?.Pending ?? []).Path);
        Assert.Equal(7, navigator.Execution?.Id.Value);

        content.Commands = [];
        content.Task = null;
        content.Execution = null;
        navigator.Refresh();

        Assert.Empty(navigator.Commands);
        Assert.Null(navigator.Task);
        Assert.Null(navigator.Execution);
    }

    [Fact(DisplayName = "内容给出的动态下级页排在静态下级页之后并可进入")]
    public void Dynamic_children_follow_the_static_ones_and_can_be_entered()
    {
        CountingContent content = new()
        {
            Children = [new PageDescriptor("动态", "动态页", [])],
        };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        PageDescriptor tasks = navigator.Current.Children.First(child => child.Name == PageNames.Tasks);
        content.Children = [];
        navigator.Enter(tasks);
        content.Children = [new PageDescriptor("任务里的页", "任务里的页", [])];

        navigator.Refresh();

        Assert.Equal(["任务里的页"], navigator.Children.Select(child => child.Name));
        navigator.Enter(navigator.Children[0]);
        Assert.Equal(
            $"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}{PagePath.Separator}任务里的页",
            navigator.Path.Title);
    }

    [Fact(DisplayName = "内容给出的页名刷新本帧标题，返回上级时上级标题照样还原")]
    public void Content_names_refresh_the_frame_title_and_survive_going_back()
    {
        CountingContent content = new();
        content.Names[PageNames.Tasks] = "任务列表";
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        PageDescriptor tasks = navigator.Current.Children.First(child => child.Name == PageNames.Tasks);
        navigator.Enter(tasks);

        Assert.Equal($"{PageNames.Root}{PagePath.Separator}任务列表", navigator.Path.Title);

        content.Names[PageNames.Tasks] = "任务 00000001 示例任务";
        content.Names["子页"] = "子页标题";
        navigator.Enter(new PageDescriptor("子页", "子页", []));
        Assert.Equal(
            $"{PageNames.Root}{PagePath.Separator}任务列表{PagePath.Separator}子页标题",
            navigator.Path.Title);

        // 返回上级即重载上级，上级标题随之取到内容给出的新页名
        navigator.Back();

        Assert.Equal($"{PageNames.Root}{PagePath.Separator}任务 00000001 示例任务", navigator.Path.Title);
        Assert.Equal(PageNames.Tasks, navigator.Path.Keys[1]);
    }

    /// <summary>通过异步路径读取的内容来源。</summary>
    private sealed class AsyncContent : IPageContent
    {
        /// <summary>读取次数。</summary>
        public int Reads { get; private set; }

        /// <inheritdoc/>
        public PageDocument Read(PagePath path) => PageDocument.Text([new PageLine(path.Title, Tone.Normal)]);

        /// <inheritdoc/>
        public async Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            Reads++;

            return Read(path);
        }
    }

    /// <summary>读取即抛异常的内容来源。</summary>
    private sealed class ThrowingContent : IPageContent
    {
        /// <inheritdoc/>
        public PageDocument Read(PagePath path) => throw new InvalidOperationException("读取失败。");
    }

    /// <summary>记录读取次数并给出可替换命令、快照、下级页与页名的内容来源。</summary>
    private sealed class CountingContent : IPageContent
    {
        /// <summary>各页都给出的命令。</summary>
        public IReadOnlyList<PageCommand> Commands { get; set; } = [];

        /// <summary>各页都给出的任务快照。</summary>
        public TaskSnapshot? Task { get; set; }

        /// <summary>各页都给出的执行快照。</summary>
        public Kernel.Execution.Shared.State.ExecutionSnapshot? Execution { get; set; }

        /// <summary>各页都给出的动态下级页。</summary>
        public IReadOnlyList<PageDescriptor> Children { get; set; } = [];

        /// <summary>按页面名给出的页名，没有条目即不给页名。</summary>
        public Dictionary<string, string> Names { get; } = new(StringComparer.Ordinal);

        /// <summary>内容读取次数。</summary>
        public int Reads { get; private set; }

        /// <inheritdoc/>
        public PageDocument Read(PagePath path)
        {
            Reads++;

            return PageDocument.Text([new PageLine(path.Title, Tone.Normal)]) with
            {
                Commands = Commands,
                Context = new PageCommandContext { Task = Task, Execution = Execution },
                Children = Children,
                Name = Names.GetValueOrDefault(path.Keys[^1]),
            };
        }
    }
}