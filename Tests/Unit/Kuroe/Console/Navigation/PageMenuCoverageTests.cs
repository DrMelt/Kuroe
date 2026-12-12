using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Navigation;

/// <summary>逐页菜单的集合与出现条件：正文段承担的下级页不再进入菜单，随后刷新、该页命令、最后返回；
/// 只读页只给刷新与返回；主菜单只有退出、不给刷新，因为首屏横幅只用一次。命令的出现条件由该页状态决定，
/// 条件不成立时该命令不在菜单里。全程以端口替身与固定时钟驱动，不启动终端。</summary>
public sealed class PageMenuCoverageTests
{
    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    /// <summary>流程详情的页名。</summary>
    private const string TemplateName = "默认 · 图流程";

    [Fact(DisplayName = "主菜单正文列出入口，菜单只以退出收尾且不给刷新")]
    public void Root_page_lists_the_entries_in_the_body_and_ends_with_exit()
    {
        PageNavigator navigator = Navigator();

        // 主菜单不给刷新：首屏横幅只用一次，主菜单刷新只会重绘出空正文
        Assert.Equal([PageNames.Exit], navigator.Menu.Select(item => item.Label));
        Assert.Equal(
            PageCatalog.Root().Children.Select(child => child.Key),
            PageViews.OpenTargets(PageViews.Entries(navigator.Document!)));
    }

    [Fact(DisplayName = "会话列表菜单为刷新、新建会话、选择会话与返回")]
    public void Session_list_menu_lists_its_two_commands()
    {
        PageNavigator navigator = Navigator();
        Enter(navigator, PageNames.Assistant);
        Enter(navigator, PageNames.SessionList);

        Assert.Equal(
            [
                PageNames.Refresh,
                CommandLabels.NewSession,
                CommandLabels.SelectSession,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "任务列表菜单先列任务，随后刷新、提交与清理")]
    public void Task_list_menu_lists_submit_and_clear()
    {
        TaskSnapshot task = TaskSnapshots.Settled(1);
        PageNavigator navigator = Navigator(task);
        Enter(navigator, PageNames.Tasks);

        Assert.Equal(
            [
                PageNames.Refresh,
                CommandLabels.Submit,
                CommandLabels.Clear,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "提交任务的流程选择页只有刷新与返回，开始输入页给提交命令")]
    public void Submit_pages_offer_their_commands()
    {
        PageNavigator navigator = Navigator(flows: new StubFlowTemplates(Template()));
        Enter(navigator, PageNames.Tasks);
        navigator.Enter(new PageDescriptor(PageKeys.SubmitTask, PageNames.SubmitTask, []));

        Assert.Equal(
            [PageNames.Refresh, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        PageDescriptor form = Assert.Single(navigator.Children);
        Assert.Equal(CommandLabels.StartInputTitle, form.Name);

        navigator.Enter(form);
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.SubmitDraft, PageNames.Back],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "等待输入的概览给出回答命令，没有获批节点时不给批准")]
    public void Overview_commands_follow_the_pending_state()
    {
        TaskSnapshot waiting = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, "要什么"));
        PageNavigator navigator = Navigator(waiting);
        Enter(navigator, PageNames.Tasks);
        Enter(navigator, Labels.TaskPage(waiting.Id, waiting.Title));

        Assert.Equal(
            [
                PageNames.NodeTree,
                PageNames.Records,
                PageNames.Refresh,
                CommandLabels.Answer,
                CommandLabels.Pause,
                CommandLabels.StopTask,
                CommandLabels.Rename,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "已完成的任务概览只给改标题，没有推进类命令")]
    public void Settled_overviews_keep_only_the_rename()
    {
        TaskSnapshot done = TaskSnapshots.With(1, TaskState.Done);
        PageNavigator navigator = Navigator(done);
        Enter(navigator, PageNames.Tasks);
        Enter(navigator, Labels.TaskPage(done.Id, done.Title));

        Assert.Equal(
            [PageNames.NodeTree, PageNames.Records, PageNames.Refresh, CommandLabels.Rename, PageNames.Back],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "执行详情只在执行尚未结束时给停止命令，收口后不再出现")]
    public void Execution_detail_only_offers_stop_while_running()
    {
        ExecutionSnapshot running = TaskSnapshots.Snapshot(7);
        ExecutionSnapshot settled = TaskSnapshots.Snapshot(8, ExecutionState.Succeeded);
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Running, [], [running, settled]);
        PageNavigator navigator = Navigator(task);
        Enter(navigator, PageNames.Tasks);
        Enter(navigator, Labels.TaskPage(task.Id, task.Title));

        Enter(navigator, Labels.ExecutionPage(running.Id, "节点甲"));
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.StopExecution, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        navigator.Back();
        Enter(navigator, Labels.ExecutionPage(settled.Id, "节点甲"));
        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "流程列表给导入命令，流程详情与工具页都只有刷新与返回")]
    public void Flow_and_tool_pages_keep_only_refresh_and_back_where_read_only()
    {
        PageNavigator navigator = Navigator(flows: new StubFlowTemplates(Template()));
        Enter(navigator, PageNames.Flows);

        Assert.Equal(
            [PageNames.Refresh, CommandLabels.ImportFlow, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        Enter(navigator, TemplateName);
        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));

        navigator.Back();
        navigator.Back();
        Enter(navigator, PageNames.Tools);
        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "目录页给全局维护命令，提供商详情给该提供商的维护命令")]
    public void Catalog_pages_offer_their_commands()
    {
        PageNavigator navigator = Navigator(catalog: Catalog());
        Enter(navigator, PageNames.Catalog);

        Assert.Equal(
            [
                PageNames.Refresh,
                CommandLabels.AddProvider,
                CommandLabels.SelectModel,
                CommandLabels.RemoveModel,
                CommandLabels.ExportCatalog,
                CommandLabels.ImportCatalog,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));

        navigator.Enter(new PageDescriptor(PageKeys.AddProvider, PageNames.AddProvider, []));
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.SubmitProvider, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        navigator.Back();
        Enter(navigator, "示例提供商");
        Assert.Equal(
            [
                PageNames.Refresh,
                CommandLabels.SetProviderKey,
                CommandLabels.AddModel,
                CommandLabels.RemoveModel,
                CommandLabels.RemoveProvider,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "设置页按可写项列下级页，编辑页按用户层是否设置给删除命令")]
    public void Setting_pages_offer_their_commands()
    {
        PageNavigator navigator = Navigator(settings: Settings());
        Enter(navigator, PageNames.Settings);

        Assert.Equal(
            [PageNames.Refresh, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        Enter(navigator, "Assistant:Language");
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.ClearSetting, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        navigator.Back();
        Enter(navigator, "Logging:Level");
        Assert.Equal(
            [PageNames.Refresh, PageNames.Back],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "条目、表格行与树节点携带的打开目标都不再重复进入菜单")]
    public void Segment_targets_are_not_repeated_in_the_menu()
    {
        PageDescriptor fromEntry = new("动态:条目", "条目里的页", []);
        PageDescriptor fromRow = new("动态:行", "行里的页", []);
        PageDescriptor fromNode = new("动态:节点", "节点里的页", []);
        PageDescriptor unreached = new("动态:未承担", "未承担的页", []);
        StubSegments content = new([
            new PageSegment.Entries([PageEntry.Open("条目", Tone.Normal, fromEntry)]),
            new PageSegment.Table(new PageTable(["列"], [new PageTableRow(["值"], PageRowAction.Open(fromRow))])),
            new PageSegment.Tree(new PageTree([new PageTreeNode("根", [], PageRowAction.Open(fromNode))])),
        ])
        {
            Children = [fromEntry, fromRow, fromNode, unreached],
        };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        Assert.Equal(
            [
                unreached.Name,
                PageNames.Refresh,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "条目段承担的下级页同样不再进入菜单")]
    public void Entry_segment_targets_are_not_repeated_in_the_menu()
    {
        PageDescriptor fromDetail = new("动态:详情条目", "详情里的页", []);
        StubSegments content = new([new PageSegment.Entries([PageEntry.Open("详情条目", Tone.Normal, fromDetail)])])
        {
            Children = [fromDetail],
        };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    /// <summary>进入菜单里名字含给定片段的下级页，用于页名带前缀或后缀的动态下级页。</summary>
    private static void Enter(PageNavigator navigator, string name) =>
        navigator.Enter(navigator.Children.First(child => child.Name.Contains(name, StringComparison.Ordinal)));

    /// <summary>一个已读首屏的内容来源驱动的导航：一个会话、一个任务、可选的流程、目录与设置。</summary>
    private static PageNavigator Navigator(
        TaskSnapshot? task = null,
        StubFlowTemplates? flows = null,
        StubCatalogPort? catalog = null,
        StubSettingsPort? settings = null)
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        assistant.Sessions.Add(assistant.CurrentSession);
        TuiPageContent content = new(
            new StubTaskReader(task ?? TaskSnapshots.Settled(1)),
            Summary,
            FakeTime.At(),
            assistant,
            flows ?? new StubFlowTemplates(),
            new StubFlowLibrary(),
            new StubToolCatalog(),
            catalog ?? new StubCatalogPort(),
            settings ?? new StubSettingsPort(),
            TestPresentations.Catalog(),
            new ProcessRecordPresentationCatalog(),
            TestPageShapes.Registry());
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();

        return navigator;
    }

    /// <summary>一个带实现的流程模板，节点树里只有一个待执行的步骤。</summary>
    private static FlowTemplateView Template() =>
        new(
            "默认",
            null,
            [],
            [TaskSnapshots.Step("节点甲", FlowItemState.Pending)],
            [],
            TaskSnapshots.Implementation,
            FlowPageShapes.Block,
            [])
        {
            Engine = "图流程",
        };

    /// <summary>一个含提供商与模型的目录。</summary>
    private static StubCatalogPort Catalog() => new()
    {
        Snapshot = new CatalogView(
            [new ProviderEntry("示例提供商", "https://example.test", false)],
            [new ModelEntry("示例模型", "示例提供商", "provider-model", true)],
            "示例模型"),
    };

    /// <summary>一个按路径可写的设置节，其中一项已在用户层设置。</summary>
    private static StubSettingsPort Settings()
    {
        StubSettingsPort settings = new();
        settings.SettingSections.Add(new SettingSectionView(
            "助手",
            [
                new SettingEntryView("Assistant:Language", "回复语言", "zh-CN", true),
                new SettingEntryView("Logging:Level", "日志级别", "Information", false),
            ]));
        settings.UserLayerPaths.Add("Assistant:Language");

        return settings;
    }

    /// <summary>给出固定段序列的内容来源，各页都给出同一组段与同一组动态下级页。</summary>
    private sealed class StubSegments(IReadOnlyList<PageSegment> segments) : IPageContent
    {
        /// <summary>各页都给出的动态下级页。</summary>
        public IReadOnlyList<PageDescriptor> Children { get; init; } = [];

        /// <inheritdoc/>
        public PageDocument Read(PagePath path) =>
            new(new PageViewModel.BlockPage(segments)) { Children = Children };
    }
}