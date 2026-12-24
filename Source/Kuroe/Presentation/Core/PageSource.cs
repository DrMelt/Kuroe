using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>页面内容的只读来源：主菜单给启动横幅与回到主菜单后的规模概览，助手给会话页与会话列表，
/// 流程、工具、模型与提供商、设置按页给出浏览与维护动作，任务按层级给列表、概览、执行详情与两个只读页。
/// 目录、设置与提交页由独立构建器给出，其余页面的段落、命令、下级页与页名在本类内构建；
/// 任务与执行快照只进入命令上下文，内容只经端口取数据，不判断菜单出现条件的领域规则。</summary>
/// <param name="session">统一的代码接口会话，页面内容只经它取数据。</param>
public sealed class PageSource(
    IKuroeSession session) : IPageContent
{
    private readonly StartupBanner _banner = new(session.Summary);
    private readonly DialoguePage _dialogue = new(session.Assistant);
    private readonly TaskOverviewPage _overview = new(session.Tasks, () => session.Now);
    private readonly ExecutionDetailPage _execution = new(session.Tasks, () => session.Now);
    private readonly FlowDetailPage _flowDetail = new(session.Flows);
    private readonly CatalogPage _catalogPage = new(session.Catalog);
    private readonly SettingsPage _settingsPage = new(session.Settings);
    private readonly SubmitPage _submitPage = new(session.Flows, session.Library);

    /// <inheritdoc/>
    public PageDocument Read(PagePath path)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count == 0)
        {
            return PageFallbacks.Missing();
        }

        if (keys.Count == 1)
        {
            return RootPage();
        }

        return keys[1] switch
        {
            PageNames.Tasks => TaskPage(keys),
            PageNames.Assistant => _dialogue.Read(path),
            PageNames.Flows => FlowPage(keys),
            PageNames.Tools => keys.Count == 2 ? ToolPage() : PageFallbacks.Missing(),
            PageNames.Catalog => _catalogPage.Read(keys),
            PageNames.Settings => _settingsPage.Read(keys),
            _ => PageFallbacks.Missing(),
        };
    }

    /// <summary>异步读取页面内容，助手历史经异步端口读取，其余端口保持同步。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count >= 2 && keys[1] == PageNames.Assistant)
        {
            return await _dialogue.ReadAsync(path).ConfigureAwait(false);
        }

        return Read(path);
    }

    /// <summary>主菜单：首屏给启动横幅，回到主菜单时给当前模型与任务、目录、流程、工具的规模，随后是入口条目。</summary>
    private PageDocument RootPage()
    {
        IReadOnlyList<PageLine> banner = _banner.Next();
        List<PageEntry> entries = [.. banner.Select(PageEntry.From)];
        if (banner.Count == 0)
        {
            entries.AddRange(RootOverview());
        }

        entries.AddRange(PageCatalog.Root().Children.Select(child =>
            PageEntry.Open(child.Name, Tone.Normal, child)));

        return new PageDocument(new PageContent.BlockPage([new PageSegment.Entries(entries)]))
        {
            Name = PageNames.Root,
        };
    }

    /// <summary>主菜单概览：当前模型、任务与在跑执行、目录、流程与工具的规模。</summary>
    private IReadOnlyList<PageEntry> RootOverview()
    {
        CatalogView catalogView = session.Catalog.Read();
        IReadOnlyList<TaskSummary> summaries = session.Tasks.Summaries();
        int taskCount = summaries.Count;
        int liveCount = summaries.Sum(task => task.LiveExecutions);

        return
        [
            PageEntry.From(CatalogLines.CurrentModelLine(catalogView)),
            PageEntry.From(PageLine.Hint($"任务 {taskCount} 个 · 在跑执行 {liveCount} 个")),
            PageEntry.From(PageLine.Hint(
                $"提供商 {catalogView.Providers.Count} 个 · 模型 {catalogView.Models.Count} 个"
                + $" · 流程 {session.Flows.All().Count} 条 · 工具 {session.Tools.All().Count} 个")),
            PageEntry.Plain(string.Empty, Tone.Normal),
        ];
    }

    /// <summary>流程层级：流程列表与流程详情。</summary>
    private PageDocument FlowPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return FlowList();
        }

        return keys.Count == 3 && PageKeys.TryFlow(keys[2], out string name, out string implementation)
            ? _flowDetail.Read(name, implementation)
            : PageFallbacks.Missing();
    }

    /// <summary>流程列表：每轮进入或刷新都先重新读取流程库，再给规模字段与逐条流程的条目段。
    /// 下级页为各流程详情，命令为导入流程；重新读取失败时先给错误文本段，已装配的流程照常列出。</summary>
    private PageDocument FlowList()
    {
        ErrorOr<Success> reloaded = session.Library.Reload();
        IReadOnlyList<FlowTemplateView> templates = session.Flows.All();
        List<PageSegment> segments = [];
        if (reloaded.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. reloaded.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))]));
        }

        if (templates.Count == 0)
        {
            segments.Add(new PageSegment.Text([PageLine.Hint(FlowLines.Empty)]));

            return new PageDocument(new PageContent.BlockPage(segments))
            {
                Commands = [PageCommand.ImportFlow],
                Children = [],
            };
        }

        List<PageDescriptor> children =
        [
            .. templates.Select(template => new PageDescriptor(
                PageKeys.Flow(template.Name, template.Implementation.Value),
                FlowLines.Label(template),
                [])),
        ];
        PageEntry[] entries =
        [
            .. templates.Select((template, index) => FlowLines.Entry(template) with
            {
                Key = children[index].Key,
                Action = PageRowAction.Open(children[index]),
            }),
        ];

        segments.Add(new PageSegment.Fields([FlowLines.Scale(templates)]) { Title = "规模" });
        segments.Add(new PageSegment.Entries(entries));

        return new PageDocument(new PageContent.BlockPage(segments))
        {
            Commands = [PageCommand.ImportFlow],
            Children = children,
        };
    }

    /// <summary>工具只读页：全部工具按路径分段成层，标准树承载层级，规模用只读文本段；
    /// 没有工具时只给来源提示的文本段。</summary>
    private PageDocument ToolPage()
    {
        IReadOnlyList<ToolCatalogEntry> entries = session.Tools.All();
        if (entries.Count == 0)
        {
            return PageDocument.Text([PageLine.Hint(ToolLines.Empty)]) with { Name = PageNames.Tools };
        }

        return new PageDocument(new PageContent.BlockPage(
        [
            new PageSegment.Text([ToolLines.Scale(entries.Count)]),
            new PageSegment.Tree(ToolLines.Tree(entries)),
        ]))
        {
            Name = PageNames.Tools,
        };
    }

    /// <summary>任务层级：任务列表、任务概览、执行详情与两个只读页，页面标识逐级定位。
    /// 执行详情可以再给出上游执行，深度不限，任务键取第三级、执行号取末级。</summary>
    private PageDocument TaskPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return TaskListPage();
        }

        if (keys[2] == PageKeys.SubmitTask)
        {
            return _submitPage.Read(keys);
        }

        return keys.Count switch
        {
            3 => UnderTask(keys[2]),
            4 => Nested(keys[2], keys[3]),
            _ => UpstreamExecution(keys[2], keys[^1]),
        };
    }

    /// <summary>上游执行的执行详情：概览之下的任意深度都按末级执行标识定位，任务键仍取第三级；
    /// 末级不是执行标识时给未接入提示。</summary>
    private PageDocument UpstreamExecution(string taskKey, string key) =>
        PageKeys.TryExecution(key, out _) ? _execution.Read(taskKey, key) : PageFallbacks.Missing();

    /// <summary>任务列表：一张标准表格，行携带打开任务概览的动作；没有任务时给一行提示文本。
    /// 下级页为各任务概览，命令为提交与清理。</summary>
    private PageDocument TaskListPage()
    {
        IReadOnlyList<TaskSummary> snapshots = session.Tasks.Summaries();
        List<PageDescriptor> children =
        [
            .. snapshots.Select(snapshot => new PageDescriptor(
                PageKeys.Task(snapshot.Id),
                Labels.TaskPage(snapshot.Id, snapshot.Title),
                [])),
        ];

        if (snapshots.Count == 0)
        {
            return new PageDocument(new PageContent.BlockPage(
                [new PageSegment.Text([PageLine.Hint(TaskList.Empty)])]))
            {
                Commands = [PageCommand.SubmitTask, PageCommand.ClearSettled],
                Children = [],
                WatchesTaskChanges = true,
            };
        }

        PageTable table = TaskList.Table(snapshots);
        IEnumerable<PageTableRow> rows = table.Rows.Select((row, index) =>
            row with { Action = PageRowAction.Open(children[index]) });

        return new PageDocument(new PageContent.BlockPage(
            [new PageSegment.Table(table with { Rows = [.. rows] })]))
        {
            Commands = [PageCommand.SubmitTask, PageCommand.ClearSettled],
            Children = children,
            WatchesTaskChanges = true,
        };
    }

    /// <summary>任务下的页面：任务概览、节点树或过程记录。</summary>
    private PageDocument UnderTask(string key)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return WithTask(treeKey, TreeNodePage);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.RecordsPrefix) is { } recordsKey
            ? WithTask(recordsKey, RecordsPage)
            : _overview.Read(key);
    }

    /// <summary>任务再下一层的页面：执行详情、节点树或过程记录；再深的上游执行同样按末级执行标识定位。</summary>
    private PageDocument Nested(string taskKey, string key)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return WithTask(treeKey, TreeNodePage);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.RecordsPrefix) is { } recordsKey
            ? WithTask(recordsKey, RecordsPage)
            : _execution.Read(taskKey, key);
    }

    /// <summary>任务节点树只读页：摘要行给出状态、进度与当前活动，标准树承载层级，开始端口为根，
    /// 等待、阻塞与执行细节都在节点文本里。</summary>
    private PageDocument TreeNodePage(TaskSnapshot task) =>
        new(new PageContent.BlockPage(
        [
            new PageSegment.Text([new PageLine(TaskProgressText.Summary(task), ToneTable.Of(task.State))]),
            new PageSegment.Tree(TreeNodeLines.Tree(task, session.Now)),
        ]))
        {
            Name = PageNames.NodeTree,
            WatchesTaskChanges = true,
            Context = new PageCommandContext { Task = task },
        };

    /// <summary>过程记录只读页：按发生顺序给出全部条目的时间线，刷新时保持展开与滚动状态。</summary>
    private PageDocument RecordsPage(TaskSnapshot task) =>
        new(new PageContent.BlockPage([ProcessTimeline.ForTask(task)]))
        {
            Name = PageNames.Records,
            WatchesTaskChanges = true,
            Context = new PageCommandContext { Task = task },
        };

    /// <summary>取任务后交给页面构建，任务不存在时给出错误行。</summary>
    private PageDocument WithTask(string taskKey, Func<TaskSnapshot, PageDocument> page)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = session.Tasks.Find(id);

        return found.IsError ? PageFallbacks.Failure(found.ErrorsOrEmptyList) : page(found.Value);
    }
}