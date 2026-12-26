using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>页面内容的只读来源：主菜单给启动横幅与回到主菜单后的规模概览，助手给会话页与会话列表，
/// 流程、工具、模型与提供商、设置按页给出浏览与维护动作，任务按层级给列表、概览、执行详情与两个只读页。</summary>
/// <param name="session">面向显示的客户端会话，页面内容只经它取数据。</param>
public sealed class PageSource(
    IClientSession session) : IPageContent
{
    private readonly StartupBanner _banner = new(session.Summary);
    private readonly DialoguePage _dialogue = new(session.Dialogue);
    private readonly TaskOverviewPage _overview = new(session.Tasks, () => session.Now);
    private readonly ExecutionDetailPage _execution = new(session.Tasks, () => session.Now);
    private readonly FlowDetailPage _flowDetail = new(session.Flows);
    private readonly CatalogPage _catalogPage = new(session.Catalog);
    private readonly SettingsPage _settingsPage = new(session.Settings);
    private readonly SubmitPage _submitPage = new(session.Flows);

    /// <inheritdoc/>
    public async Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count == 0)
        {
            return PageFallbacks.Missing();
        }

        if (keys.Count == 1)
        {
            return await RootPageAsync(cancellationToken).ConfigureAwait(false);
        }

        return keys[1] switch
        {
            PageNames.Tasks => await TaskPageAsync(keys, cancellationToken).ConfigureAwait(false),
            PageNames.Assistant => await _dialogue.ReadAsync(path, cancellationToken).ConfigureAwait(false),
            PageNames.Flows => await FlowPageAsync(keys, cancellationToken).ConfigureAwait(false),
            PageNames.Tools => keys.Count == 2
                ? await ToolPageAsync(cancellationToken).ConfigureAwait(false)
                : PageFallbacks.Missing(),
            PageNames.Catalog => await _catalogPage.ReadAsync(keys, cancellationToken).ConfigureAwait(false),
            PageNames.Settings => await _settingsPage.ReadAsync(keys, cancellationToken).ConfigureAwait(false),
            _ => PageFallbacks.Missing(),
        };
    }

    /// <summary>主菜单：首屏给启动横幅，回到主菜单时给当前模型与任务、目录、流程、工具的规模，随后是入口条目。</summary>
    private async Task<PageDocument> RootPageAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<PageLine> banner = _banner.Next();
        List<PageEntry> entries = [.. banner.Select(PageEntry.From)];
        if (banner.Count == 0)
        {
            entries.AddRange(await RootOverviewAsync(cancellationToken).ConfigureAwait(false));
        }

        entries.Add(PageEntry.From(ServerStatusLines.Line(session.Connection)));
        entries.AddRange(PageCatalog.Root().Children.Select(child =>
            PageEntry.Open(child.Name, Tone.Normal, child)));

        return new PageDocument(new PageContent.BlockPage([new PageSegment.Entries(entries)]))
        {
            Name = PageNames.Root,
        };
    }

    /// <summary>主菜单概览：当前模型、任务与在跑执行、目录、流程与工具的规模；某项读取失败时逐条写出错误行而不给假零。</summary>
    private async Task<IReadOnlyList<PageEntry>> RootOverviewAsync(CancellationToken cancellationToken)
    {
        ErrorOr<CatalogView> catalog = await session.Catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        ErrorOr<IReadOnlyList<TaskSummary>> tasks = await session.Tasks.SummariesAsync(cancellationToken)
            .ConfigureAwait(false);
        ErrorOr<IReadOnlyList<FlowTemplateView>> flows = await session.Flows.AllAsync(cancellationToken)
            .ConfigureAwait(false);
        ErrorOr<IReadOnlyList<ToolCatalogEntry>> tools = await session.Tools.AllAsync(cancellationToken)
            .ConfigureAwait(false);
        List<PageEntry> entries = [];
        if (catalog.IsError)
        {
            AddErrors(entries, catalog.ErrorsOrEmptyList);
        }
        else
        {
            entries.Add(PageEntry.From(CatalogLines.CurrentModelLine(catalog.Value)));
        }

        if (tasks.IsError)
        {
            AddErrors(entries, tasks.ErrorsOrEmptyList);
        }
        else
        {
            entries.Add(PageEntry.From(PageLine.Hint(
                $"任务 {tasks.Value.Count} 个 · 在跑执行 {tasks.Value.Sum(task => task.LiveExecutions)} 个")));
        }

        if (catalog.IsError || flows.IsError || tools.IsError)
        {
            AddErrors(entries, flows.IsError ? flows.ErrorsOrEmptyList : []);
            AddErrors(entries, tools.IsError ? tools.ErrorsOrEmptyList : []);
            string providerCount = catalog.IsError ? "提供商 读取失败" : $"提供商 {catalog.Value.Providers.Count} 个";
            string modelCount = catalog.IsError ? "模型 读取失败" : $"模型 {catalog.Value.Models.Count} 个";
            string flowCount = flows.IsError ? "流程 读取失败" : $"流程 {flows.Value.Count} 条";
            string toolCount = tools.IsError ? "工具 读取失败" : $"工具 {tools.Value.Count} 个";
            entries.Add(PageEntry.From(PageLine.Hint($"{providerCount} · {modelCount} · {flowCount} · {toolCount}")));
        }
        else
        {
            entries.Add(PageEntry.From(PageLine.Hint(
                $"提供商 {catalog.Value.Providers.Count} 个 · 模型 {catalog.Value.Models.Count} 个"
                + $" · 流程 {flows.Value.Count} 条 · 工具 {tools.Value.Count} 个")));
        }

        entries.Add(PageEntry.Plain(string.Empty, Tone.Normal));

        return entries;
    }

    /// <summary>把读失败的错误逐条写成错误行。</summary>
    private static void AddErrors(List<PageEntry> entries, IReadOnlyList<Error> errors) =>
        entries.AddRange(errors.Select(error => PageEntry.From(PageLine.Error(error.Description))));

    /// <summary>流程层级：流程列表与流程详情。</summary>
    private async Task<PageDocument> FlowPageAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 2)
        {
            return await FlowListAsync(cancellationToken).ConfigureAwait(false);
        }

        return keys.Count == 3 && PageKeys.TryFlow(keys[2], out string name, out string implementation)
            ? await _flowDetail.ReadAsync(name, implementation, cancellationToken).ConfigureAwait(false)
            : PageFallbacks.Missing();
    }

    /// <summary>流程列表：每轮进入或刷新都先重新读取流程库，再给规模字段与逐条流程的条目段。</summary>
    private async Task<PageDocument> FlowListAsync(CancellationToken cancellationToken)
    {
        ErrorOr<Success> reloaded = await session.Flows.ReloadAsync(cancellationToken).ConfigureAwait(false);
        List<PageSegment> segments = [];
        if (reloaded.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. reloaded.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))]));
        }

        ErrorOr<IReadOnlyList<FlowTemplateView>> read = await session.Flows.AllAsync(cancellationToken)
            .ConfigureAwait(false);
        if (read.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. read.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))]));

            return new PageDocument(new PageContent.BlockPage(segments))
            {
                Commands = [PageCommand.ImportFlow],
                Children = [],
            };
        }

        IReadOnlyList<FlowTemplateView> templates = read.Value;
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

    /// <summary>工具只读页：全部工具按路径分段成层，标准树承载层级，规模用只读文本段。</summary>
    private async Task<PageDocument> ToolPageAsync(CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<ToolCatalogEntry>> read = await session.Tools.AllAsync(cancellationToken)
            .ConfigureAwait(false);
        if (read.IsError)
        {
            return PageFallbacks.Failure(read.ErrorsOrEmptyList) with { Name = PageNames.Tools };
        }

        IReadOnlyList<ToolCatalogEntry> entries = read.Value;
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

    /// <summary>任务层级：任务列表、任务概览、执行详情与两个只读页，页面标识逐级定位。</summary>
    private async Task<PageDocument> TaskPageAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 2)
        {
            return await TaskListPageAsync(cancellationToken).ConfigureAwait(false);
        }

        if (keys[2] == PageKeys.SubmitTask)
        {
            return await _submitPage.ReadAsync(keys, cancellationToken).ConfigureAwait(false);
        }

        return keys.Count switch
        {
            3 => await UnderTaskAsync(keys[2], cancellationToken).ConfigureAwait(false),
            4 => await NestedAsync(keys[2], keys[3], cancellationToken).ConfigureAwait(false),
            _ => await UpstreamExecutionAsync(keys[2], keys[^1], cancellationToken).ConfigureAwait(false),
        };
    }

    private Task<PageDocument> UpstreamExecutionAsync(string taskKey, string key, CancellationToken cancellationToken) =>
        PageKeys.TryExecution(key, out _)
            ? _execution.ReadAsync(taskKey, key, cancellationToken)
            : Task.FromResult(PageFallbacks.Missing());

    /// <summary>任务列表：一张标准表格，行携带打开任务概览的动作；没有任务时给一行提示文本。</summary>
    private async Task<PageDocument> TaskListPageAsync(CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<TaskSummary>> read = await session.Tasks.SummariesAsync(cancellationToken)
            .ConfigureAwait(false);
        if (read.IsError)
        {
            return PageFallbacks.Failure(read.ErrorsOrEmptyList) with { WatchesTaskChanges = true };
        }

        IReadOnlyList<TaskSummary> snapshots = read.Value;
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

    private async Task<PageDocument> UnderTaskAsync(string key, CancellationToken cancellationToken)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return await WithTaskAsync(treeKey, TreeNodePage, cancellationToken).ConfigureAwait(false);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.RecordsPrefix) is { } recordsKey
            ? await WithTaskAsync(recordsKey, RecordsPage, cancellationToken).ConfigureAwait(false)
            : await _overview.ReadAsync(key, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PageDocument> NestedAsync(string taskKey, string key, CancellationToken cancellationToken)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return await WithTaskAsync(treeKey, TreeNodePage, cancellationToken).ConfigureAwait(false);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.RecordsPrefix) is { } recordsKey
            ? await WithTaskAsync(recordsKey, RecordsPage, cancellationToken).ConfigureAwait(false)
            : await _execution.ReadAsync(taskKey, key, cancellationToken).ConfigureAwait(false);
    }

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

    private PageDocument RecordsPage(TaskSnapshot task) =>
        new(new PageContent.BlockPage([ProcessTimeline.ForTask(task)]))
        {
            Name = PageNames.Records,
            WatchesTaskChanges = true,
            Context = new PageCommandContext { Task = task },
        };

    private async Task<PageDocument> WithTaskAsync(
        string taskKey,
        Func<TaskSnapshot, PageDocument> page,
        CancellationToken cancellationToken)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = await session.Tasks.FindAsync(id, cancellationToken).ConfigureAwait(false);

        return found.IsError ? PageFallbacks.Failure(found.ErrorsOrEmptyList) : page(found.Value);
    }
}
