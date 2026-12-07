using ErrorOr;
using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console;

/// <summary>页面内容的只读来源：主菜单给启动横幅与回到主菜单后的规模概览，任务是三级下钻与两个只读页，助手给会话页与会话列表，
/// 流程、工具、模型与提供商、设置按页给出浏览与维护动作。块、命令、动态下级页、页名与对话工作区在此给出，渲染由界面决定。
/// 内容只经端口取数据，不判断菜单出现条件的领域规则，命令只取自该页正展示的快照或端口给出的现状。</summary>
/// <param name="tasks">任务快照的只读查询面。</param>
/// <param name="summary">启动摘要，供首屏横幅使用。</param>
/// <param name="time">打时间戳用的时钟，用于算未收口执行的耗时。</param>
/// <param name="assistant">内置助手会话的端口。</param>
/// <param name="flows">流程模板目录的只读入口。</param>
/// <param name="library">流程库的维护入口，进入流程页时重新读取文件。</param>
/// <param name="tools">工具条目目录。</param>
/// <param name="catalog">模型与提供商目录的端口。</param>
/// <param name="settings">生效配置的端口。</param>
internal sealed class TuiPageContent(
    ITaskReader tasks,
    StartupSummary summary,
    TimeProvider time,
    IAssistantSessions assistant,
    IFlowTemplates flows,
    IFlowLibraryPort library,
    IToolCatalog tools,
    ICatalogPort catalog,
    ISettingsPort settings) : IPageContent
{
    private readonly StartupBanner _banner = new(summary);

    /// <inheritdoc/>
    public PageView Read(PagePath path)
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
            PageNames.Assistant => AssistantPage(keys),
            PageNames.Flows => FlowPage(keys),
            PageNames.Tools => keys.Count == 2 ? ToolPage() : PageFallbacks.Missing(),
            PageNames.Catalog => CatalogPage(keys),
            PageNames.Settings => SettingsPage(keys),
            _ => PageFallbacks.Missing(),
        };
    }

    /// <summary>异步读取在后台线程完成，端口同步调用不占用界面线程。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public Task<PageView> ReadAsync(PagePath path, CancellationToken cancellationToken = default) =>
        Task.Run(() => Read(path), cancellationToken);

    /// <summary>主菜单：首屏给启动横幅，回到主菜单时给当前模型与任务、目录、流程、工具的规模，随后是入口条目。</summary>
    private PageView RootPage()
    {
        IReadOnlyList<ContentLine> banner = _banner.Next();
        List<PageEntry> entries = [.. banner.Select(PageEntry.From)];
        if (banner.Count == 0)
        {
            entries.AddRange(RootOverview());
        }

        entries.AddRange(PageCatalog.Root().Children.Select(child =>
            PageEntry.Open(child.Name, Tone.Normal, child)));

        return new PageView([new PageEntryBlock(entries)]) { Name = PageNames.Root };
    }

    /// <summary>主菜单概览：当前模型、任务与在跑执行、目录、流程与工具的规模。</summary>
    private IReadOnlyList<PageEntry> RootOverview()
    {
        CatalogView catalogView = catalog.Read();
        int taskCount = tasks.Snapshots().Count;
        int liveCount = tasks.LiveExecutions().Count;

        return
        [
            PageEntry.From(CatalogLines.CurrentModelLine(catalogView)),
            PageEntry.From(new ContentLine(
                $"任务 {taskCount} 个 · 在跑执行 {liveCount} 个",
                Tone.Hint)),
            PageEntry.From(new ContentLine(
                $"提供商 {catalogView.Providers.Count} 个 · 模型 {catalogView.Models.Count} 个"
                + $" · 流程 {flows.All().Count} 条 · 工具 {tools.All().Count} 个",
                Tone.Hint)),
            PageEntry.Plain(string.Empty, Tone.Normal),
        ];
    }

    /// <summary>助手层级：会话页与会话列表，会话列表一条一个会话。</summary>
    private PageView AssistantPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return Session();
        }

        return keys[2] == PageNames.SessionList
            ? SessionListPage()
            : PageFallbacks.Missing();
    }

    /// <summary>会话页：会话标题、模型、回复语言、模式与状态，随后是历史与尾部执行。
    /// 读取失败先给错误行且尾部照常显示；历史整体取不到时只给头部与错误行。</summary>
    private PageView Session()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        if (assistant.Active is not { } session)
        {
            return PageView.Text(AssistantLines.None()) with
            {
                Commands = [PageCommand.NewSession],
                Children = AssistantChildren(),
                Name = PageNames.Assistant,
                Chat = AssistantLines.Chat(null, null, sessions),
            };
        }

        ErrorOr<DialogueHistoryView> history = assistant.History(session.Id);
        DialogueHistoryView read = history.IsError
            ? new DialogueHistoryView([], [], history.ErrorsOrEmptyList)
            : history.Value;
        IReadOnlyList<ContentLine> lines = history.IsError
            ? AssistantLines.Failed(session, history.ErrorsOrEmptyList)
            : AssistantLines.Of(session, read);

        return PageView.Text(lines) with
        {
            Commands =
            [
                PageCommand.SendMessage,
                PageCommand.SwitchModel,
                PageCommand.SwitchMode,
                PageCommand.RenameSession,
                PageCommand.DeleteSession,
            ],
            Children = AssistantChildren(),
            Name = session.Title,
            Chat = AssistantLines.Chat(session, read, sessions),
        };
    }

    /// <summary>会话列表页：一条一个会话，条目携带选择会话的动作；没有会话时只给一行提示。
    /// 命令为新建会话与选择会话。</summary>
    private PageView SessionListPage()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        IReadOnlyList<IPageBlock> main = sessions.Count == 0
            ? [new PageTextBlock([new ContentLine(SessionListLines.Empty, Tone.Hint)])]
            : [new PageEntryBlock(SessionListLines.Entries(sessions))];

        return new PageView(main)
        {
            Commands = [PageCommand.NewSession, PageCommand.SelectSession],
            Name = PageNames.SessionList,
        };
    }

    /// <summary>助手页给出的下级页：会话列表。会话页本身不是下级页，进入助手入口即是会话页。</summary>
    private static IReadOnlyList<PageDescriptor> AssistantChildren() =>
        [new PageDescriptor(PageNames.SessionList, [])];

    /// <summary>目录页给出的下级页：每个提供商详情页。</summary>
    private static IReadOnlyList<PageDescriptor> CatalogChildren(CatalogView view) =>
    [
        .. view.Providers.Select(provider => new PageDescriptor(
            PageKeys.Provider(provider.Name),
            provider.Name,
            [])),
    ];

    /// <summary>流程层级：流程列表与流程详情。</summary>
    private PageView FlowPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return FlowList();
        }

        return keys.Count == 3 && PageKeys.TryFlow(keys[2], out string name, out string implementation)
            ? FlowDetail(name, implementation)
            : PageFallbacks.Missing();
    }

    /// <summary>流程列表：每轮进入或刷新都先重新读取流程库，再给规模字段与逐条流程的条目块。
    /// 下级页为各流程详情，命令为导入流程；重新读取失败时先给错误文本块，已装配的流程照常列出。</summary>
    private PageView FlowList()
    {
        ErrorOr<Success> reloaded = library.Reload();
        IReadOnlyList<FlowTemplateView> templates = flows.All();
        List<IPageBlock> main = [];
        if (reloaded.IsError)
        {
            main.Add(new PageTextBlock([.. reloaded.ErrorsOrEmptyList
                .Select(error => new ContentLine(error.Description, Tone.Error))]));
        }

        if (templates.Count == 0)
        {
            main.Add(new PageTextBlock([new ContentLine(FlowLines.Empty, Tone.Hint)]));

            return new PageView(main)
            {
                Commands = [PageCommand.ImportFlow],
                Children = [],
            };
        }

        List<PageDescriptor> children =
        [
            .. templates.Select(template => new PageDescriptor(
                PageKeys.Flow(template.Name, template.Implementation?.Value),
                template.Label,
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

        main.Add(new PageFieldBlock([FlowLines.Scale(templates)], "规模"));
        main.Add(new PageEntryBlock(entries));

        return new PageView(main)
        {
            Commands = [PageCommand.ImportFlow],
            Children = children,
        };
    }

    /// <summary>流程详情：字段与开始端口进字段块，容器与执行节点进节点树块，只读呈现。</summary>
    private PageView FlowDetail(string name, string implementation)
    {
        FlowTemplateView? template = flows.All().FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal)
            && string.Equals(candidate.Implementation?.Value ?? string.Empty, implementation, StringComparison.Ordinal));

        if (template is null)
        {
            return PageFallbacks.Missing();
        }

        return new PageView(
        [
            new PageFieldBlock(FlowLines.DetailFields(template), "流程"),
            new PageTreeBlock(FlowLines.Tree(template)),
        ])
        {
            Name = template.Label,
        };
    }

    /// <summary>工具只读页：全部工具按路径分段成层，标准树承载层级，规模用只读文本块；
    /// 没有工具时只给来源提示的文本块。</summary>
    private PageView ToolPage()
    {
        IReadOnlyList<ToolCatalogEntry> entries = tools.All();
        if (entries.Count == 0)
        {
            return PageView.Text([new ContentLine(ToolLines.Empty, Tone.Hint)]) with { Name = PageNames.Tools };
        }

        return new PageView(
        [
            new PageTextBlock([ToolLines.Scale(entries.Count)]),
            new PageTreeBlock(ToolLines.Tree(entries)),
        ])
        {
            Name = PageNames.Tools,
        };
    }

    /// <summary>模型与提供商层级：目录页与提供商详情。</summary>
    private PageView CatalogPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return CatalogOverview();
        }

        if (keys[2] == PageKeys.AddProvider)
        {
            return AddProviderPage();
        }

        return PageKeys.RestOf(keys[2], PageKeys.ProviderPrefix) is { Length: > 0 } provider
            ? ProviderDetail(provider)
            : PageFallbacks.Missing();
    }

    /// <summary>目录页：当前模型进字段块，提供商与模型各一张表；提供商行打开该提供商的详情，
    /// 模型行直接选择该模型，清单为空时表内给一行提示。</summary>
    private PageView CatalogOverview()
    {
        CatalogView view = catalog.Read();
        IReadOnlyList<PageDescriptor> children = CatalogChildren(view);
        PageTable providers = CatalogLines.ProviderTable(view);
        PageTable providerTable = providers with
        {
            Rows = [.. providers.Rows.Select((row, index) => index < children.Count
                ? row with { Action = PageRowAction.Open(children[index]) }
                : row)],
        };
        PageTable models = CatalogLines.ModelTable(view.Models);
        PageTable modelTable = models with
        {
            Rows = [.. models.Rows.Select((row, index) => index < view.Models.Count
                ? row with
                {
                    Action = PageRowAction.Run(new PageCommand(
                        PageCommandKind.SelectModel,
                        view.Models[index].Name)),
                }
                : row)],
        };

        return new PageView(
        [
            new PageFieldBlock([CatalogLines.CurrentModelField(view)], "当前状态"),
            new PageTableBlock(providerTable)
            {
                Title = CatalogLines.ProviderTitle(view.Providers.Count),
                ScrollsWithRegion = true,
            },
            new PageTableBlock(modelTable)
            {
                Title = CatalogLines.ModelTitle(view.Models.Count),
                ScrollsWithRegion = true,
            },
        ])
        {
            Commands =
            [
                PageCommand.AddProvider,
                PageCommand.SelectModel,
                PageCommand.RemoveModel,
                PageCommand.ExportCatalog,
                PageCommand.ImportCatalog,
            ],
            Children = children,
        };
    }

    /// <summary>添加提供商页：名称、端点与凭据进正文表单，提交后回到目录页。</summary>
    private static PageView AddProviderPage() =>
        new([
            new PageFormBlock(new PageForm(
                PageKeys.AddProvider,
                CatalogLines.AddProviderFormTitle,
                [
                    new FormField(CommandLabels.ProviderNameTitle),
                    new FormField(CommandLabels.ProviderEndpointTitle),
                    new FormField(CommandLabels.ProviderKeyTitle, Secret: true),
                ],
                PageCommand.SubmitProvider,
                CatalogLines.AddProviderHint)),
        ])
        {
            Commands = [PageCommand.SubmitProvider],
            Name = PageNames.AddProvider,
        };

    /// <summary>提供商详情：提供商字段块与属于它的模型表，命令限定到该提供商。</summary>
    private PageView ProviderDetail(string name)
    {
        CatalogView view = catalog.Read();
        ProviderEntry? provider = view.Providers.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal));
        if (provider is null)
        {
            return PageFallbacks.Missing();
        }

        IReadOnlyList<ModelEntry> models =
            [.. view.Models.Where(model => string.Equals(model.Provider, name, StringComparison.Ordinal))];
        PageTable modelTableSource = CatalogLines.ModelTable(models);
        PageTable modelTable = modelTableSource with
        {
            Rows = [.. modelTableSource.Rows.Select((row, index) => index < models.Count
                ? row with
                {
                    Action = PageRowAction.Run(new PageCommand(
                        PageCommandKind.SelectModel,
                        models[index].Name)),
                }
                : row)],
        };

        return new PageView(
        [
            new PageFieldBlock(CatalogLines.ProviderFields(provider), "提供商"),
            new PageTableBlock(modelTable)
            {
                Title = CatalogLines.ModelTitle(models.Count),
                ScrollsWithRegion = true,
            },
        ])
        {
            Commands =
            [
                new PageCommand(PageCommandKind.SetProviderKey, provider.Name),
                new PageCommand(PageCommandKind.AddModel, provider.Name),
                new PageCommand(PageCommandKind.RemoveModel, provider.Name),
                new PageCommand(PageCommandKind.RemoveProvider, provider.Name),
            ],
            Name = provider.Name,
        };
    }

    /// <summary>设置层级：设置页与设置项编辑页。</summary>
    private PageView SettingsPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return SettingOverview();
        }

        return keys.Count == 3 && PageKeys.RestOf(keys[2], PageKeys.SettingPrefix) is { Length: > 0 } path
            ? SettingDetail(path)
            : PageFallbacks.Missing();
    }

    /// <summary>设置页：用户层文件路径进字段块，可写设置项进一张表，下级页为各可写设置项。</summary>
    private PageView SettingOverview()
    {
        IReadOnlyList<SettingSectionView> sections = settings.Sections();
        List<PageDescriptor> children = [];
        List<PageTableRow> rows = [];

        foreach (SettingSectionView section in sections)
        {
            foreach (SettingEntryView entry in section.Entries)
            {
                if (!settings.Editable(entry.Path))
                {
                    continue;
                }

                PageDescriptor child = new(PageKeys.Setting(entry.Path), Label(entry), []);
                children.Add(child);
                rows.Add(SettingLines.Row(section.Name, entry) with
                {
                    Action = PageRowAction.Open(child),
                });
            }
        }

        List<IPageBlock> main = [new PageFieldBlock([SettingLines.FileField(settings.UserLayerFile)], "配置来源")];
        if (rows.Count == 0)
        {
            main.Add(new PageTextBlock([new ContentLine(SettingLines.NoEntries, Tone.Hint)]));
        }
        else
        {
            main.Add(new PageTableBlock(new PageTable(SettingLines.Columns, rows))
            {
                Title = SettingLines.TableTitle,
                ScrollsWithRegion = true,
            });
        }

        return new PageView(main)
        {
            Children = children,
        };
    }

    /// <summary>设置项编辑页：路径、项名、当前值与来源作为只读项，新值作为可编辑项进正文表单；
    /// 用户层已设置时另有删除命令。</summary>
    private PageView SettingDetail(string path)
    {
        SettingEntryView? entry = settings.Sections()
            .SelectMany(section => section.Entries)
            .FirstOrDefault(candidate => string.Equals(candidate.Path, path, StringComparison.Ordinal));
        if (entry is null)
        {
            return PageFallbacks.Missing();
        }

        List<IPageBlock> main = [];
        IReadOnlyList<ContentLine> notes = SettingLines.DetailNotes(entry);
        if (notes.Count > 0)
        {
            main.Add(new PageTextBlock(notes));
        }

        main.Add(new PageFormBlock(new PageForm(
            PageKeys.Setting(entry.Path),
            SettingLines.FormTitle,
            SettingLines.DetailItems(entry),
            PageCommand.SetSetting,
            SettingLines.EditHint)));

        return new PageView(main)
        {
            Commands = entry.FromUserLayer ? [PageCommand.ClearSetting] : [],
            Children = [],
        };
    }

    /// <summary>设置项下级页的页名：路径与项名。</summary>
    private static string Label(SettingEntryView entry) => $"{entry.Path} · {entry.Name}";

    /// <summary>任务层级：任务列表、任务概览、执行详情与两个只读页，页面标识逐级定位。
    /// 执行详情可以再给出上游执行，深度不限，任务键取第三级、执行号取末级，正文与四级时一致。</summary>
    private PageView TaskPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return TaskList();
        }

        if (keys[2] == PageKeys.SubmitTask)
        {
            return keys.Count switch
            {
                3 => SubmitFlowPage(),
                4 => SubmitFormPage(keys[3]),
                _ => PageFallbacks.Missing(),
            };
        }

        return keys.Count switch
        {
            3 => UnderTask(keys[2]),
            4 => Nested(keys[2], keys[3]),
            _ => UpstreamExecution(keys[2], keys[^1]),
        };
    }

    /// <summary>上游执行的执行详情：概览之下的任意深度都按末级执行标识定位，任务键仍取第三级，
    /// 正文、命令、页名与快照与四级时一致；末级不是执行标识时给未接入提示。</summary>
    private PageView UpstreamExecution(string taskKey, string key) =>
        PageKeys.TryExecution(key, out _) ? Execution(taskKey, key) : PageFallbacks.Missing();

    /// <summary>任务列表：一张标准表格，行携带打开任务概览的动作；没有任务时给一行提示文本。
    /// 下级页为各任务概览，命令为提交与清理。</summary>
    private PageView TaskList()
    {
        IReadOnlyList<TaskSnapshot> snapshots = tasks.Snapshots();
        List<PageDescriptor> children =
        [
            .. snapshots.Select(snapshot => new PageDescriptor(
                PageKeys.Task(snapshot.Id),
                Labels.TaskPage(snapshot.Id, snapshot.Title),
                [])),
        ];

        if (snapshots.Count == 0)
        {
            return new PageView([new PageTextBlock([new ContentLine(TaskListLines.Empty, Tone.Hint)])])
            {
                Commands = [PageCommand.SubmitTask, PageCommand.ClearSettled],
                Children = [],
                WatchesTaskChanges = true,
            };
        }

        PageTable table = TaskListLines.Table(snapshots);
        IEnumerable<PageTableRow> rows = table.Rows.Select((row, index) =>
            row with { Action = PageRowAction.Open(children[index]) });

        return new PageView([new PageTableBlock(table with { Rows = [.. rows] })])
        {
            Commands = [PageCommand.SubmitTask, PageCommand.ClearSettled],
            Children = children,
            WatchesTaskChanges = true,
        };
    }

    /// <summary>提交任务的流程选择页：重新读取流程库，流程进表格，行打开该流程的开始输入页；流程库为空时只给导入指引。</summary>
    private PageView SubmitFlowPage()
    {
        ErrorOr<Success> reloaded = library.Reload();
        List<IPageBlock> main = [];
        if (reloaded.IsError)
        {
            main.Add(new PageTextBlock([.. reloaded.ErrorsOrEmptyList
                .Select(error => new ContentLine(error.Description, Tone.Error))]));
        }

        IReadOnlyList<FlowTemplateView> templates = flows.All();
        if (templates.Count == 0)
        {
            main.Add(new PageTextBlock([new ContentLine(SubmitGuides.NoFlow, Tone.Hint)]));

            return new PageView(main) { Name = PageNames.SubmitTask };
        }

        List<PageDescriptor> children =
        [
            .. templates.Select(template => new PageDescriptor(
                PageKeys.Flow(template.Name, template.Implementation?.Value),
                CommandLabels.StartInputTitle,
                [])),
        ];
        PageTableRow[] rows =
        [
            .. templates.Select((template, index) => new PageTableRow(
                SubmitLines.Cells(template),
                PageRowAction.Open(children[index]))),
        ];

        main.Add(new PageTableBlock(new PageTable(SubmitLines.Columns, rows)));

        return new PageView(main)
        {
            Children = children,
            Name = PageNames.SubmitTask,
        };
    }

    /// <summary>开始输入页：按路径末级的流程标识给出表单，内容端口可填，固定值、宿主绑定与自动放行为只读项。
    /// 流程没有实现标识时只给提示，不给表单与提交命令。</summary>
    private PageView SubmitFormPage(string key)
    {
        if (!PageKeys.TryFlow(key, out string name, out string implementation))
        {
            return PageFallbacks.Missing();
        }

        FlowTemplateView? template = flows.All().FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal)
            && string.Equals(candidate.Implementation?.Value ?? string.Empty, implementation, StringComparison.Ordinal));
        if (template is null)
        {
            return PageFallbacks.Missing();
        }

        if (template.Implementation is null)
        {
            return PageView.Text([new ContentLine(SubmitGuides.NoImplementation, Tone.Hint)]) with
            {
                Name = CommandLabels.StartInputTitle,
            };
        }

        PageForm form = new(
            FormKey(key, template),
            template.Label,
            StartPorts.Items(template),
            PageCommand.SubmitDraft,
            SubmitLines.Hint);

        return new PageView([new PageFormBlock(form)])
        {
            Commands = [PageCommand.SubmitDraft],
            Name = CommandLabels.StartInputTitle,
        };
    }

    /// <summary>开始输入表单的稳定标识：流程标识与开始端口的名称、默认值、固定值、来源与宿主绑定。
    /// 同一流程的刷新沿用输入，端口或取值变化时重建。</summary>
    /// <param name="key">流程标识。</param>
    /// <param name="template">流程模板。</param>
    private static string FormKey(string key, FlowTemplateView template) =>
        $"{key}|{template.Label}|{string.Join('|', template.StartPorts.Select(port =>
            $"{port.Name}:{port.Default}:{port.Value}:{port.InputKind}:{port.HostInput}"))}";

    /// <summary>任务下的页面：任务概览、节点树或过程记录。</summary>
    private PageView UnderTask(string key)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return WithTask(treeKey, TreeNodePage);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.JournalPrefix) is { } journalKey
            ? WithTask(journalKey, JournalPage)
            : Overview(key);
    }

    /// <summary>任务概览：字段、待处理、阻塞与执行清单，下级页为各执行详情与两个只读页。</summary>
    private PageView Overview(string taskKey)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = tasks.Find(id);
        if (found.IsError)
        {
            return PageFallbacks.Failure(found.ErrorsOrEmptyList);
        }

        TaskSnapshot task = found.Value;

        return new PageView(TaskOverviewBlocks.Blocks(task, time.GetUtcNow()))
        {
            Commands = TaskCommands.Of(task),
            Task = task,
            Children = TaskChildren(task),
            Name = Labels.TaskPage(task.Id, task.Title),
            WatchesTaskChanges = true,
        };
    }

    /// <summary>任务再下一层的页面：执行详情、节点树或过程记录；再深的上游执行同样按末级执行标识定位。</summary>
    private PageView Nested(string taskKey, string key)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return WithTask(treeKey, TreeNodePage);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.JournalPrefix) is { } journalKey
            ? WithTask(journalKey, JournalPage)
            : Execution(taskKey, key);
    }

    /// <summary>执行详情：概要、输入取值、契约端口与过程记录，下级页为上游执行，命令为停止该执行。</summary>
    private PageView Execution(string taskKey, string key)
    {
        if (!PageKeys.TryExecution(key, out ExecutionId execution) || !TaskId.TryParse(taskKey, out _))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> found = tasks.FindOwnedExecution(execution);
        if (found.IsError)
        {
            return PageFallbacks.Failure(found.ErrorsOrEmptyList);
        }

        (TaskSnapshot owner, ExecutionSnapshot snapshot) = found.Value;
        DateTimeOffset now = time.GetUtcNow();

        return new PageView(
            [ExecutionDetailBlocks.Detail(owner, snapshot, now), .. ExecutionDetailBlocks.Of(owner, snapshot)])
        {
            Commands = TaskCommands.OfExecution(snapshot),
            Task = owner,
            Execution = snapshot,
            Children = Upstreams(snapshot),
            Name = Labels.ExecutionPage(snapshot.Id, snapshot.Request.Step.Value),
            WatchesTaskChanges = true,
        };
    }

    /// <summary>任务概览的下级页：各执行详情，以及节点树与过程记录两个只读页。</summary>
    private static IReadOnlyList<PageDescriptor> TaskChildren(TaskSnapshot task) =>
    [
        .. task.Executions
            .OrderBy(execution => execution.Id.Value)
            .Select(execution => new PageDescriptor(
                PageKeys.Execution(execution.Id),
                Labels.ExecutionPage(execution.Id, execution.Request.Step.Value),
                [])),
        new PageDescriptor(PageKeys.TreeNode(task.Id), PageNames.NodeTree, []) { ReadOnly = true },
        new PageDescriptor(PageKeys.Journal(task.Id), PageNames.Journal, []) { ReadOnly = true },
    ];

    /// <summary>执行详情的下级页：上游执行。</summary>
    private IReadOnlyList<PageDescriptor> Upstreams(ExecutionSnapshot execution)
    {
        if (execution.ContinuedFrom is not { } upstream)
        {
            return [];
        }

        string name = tasks.FindExecution(upstream) is { IsError: false } found
            ? Labels.ExecutionPage(upstream, found.Value.Request.Step.Value)
            : upstream.ToString();

        return [new PageDescriptor(PageKeys.Execution(upstream), name, [])];
    }

    /// <summary>任务节点树只读页：摘要行给出状态、进度与当前活动，标准树承载层级，开始端口为根，
    /// 等待、阻塞与执行细节都在节点文本里。</summary>
    private PageView TreeNodePage(TaskSnapshot task) =>
        new([
            new PageTextBlock([new ContentLine(TaskProgressText.Summary(task), ToneTable.Of(task.State))]),
            new PageTreeBlock(TreeNodeLines.Tree(task, time.GetUtcNow())),
        ])
        {
            Name = PageNames.NodeTree,
            Task = task,
            WatchesTaskChanges = true,
        };

    /// <summary>过程记录只读页：显示全部条目，文本块以任务号为稳定标识，刷新时保持滚动位置。</summary>
    private static PageView JournalPage(TaskSnapshot task) =>
        PageView.Text(JournalLines.Of(task.Journal, task.DroppedJournal), PageKeys.Journal(task.Id)) with
        {
            Name = PageNames.Journal,
            Task = task,
            WatchesTaskChanges = true,
        };

    /// <summary>取任务后交给页面构建，任务不存在时给出错误行。</summary>
    private PageView WithTask(string taskKey, Func<TaskSnapshot, PageView> page)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<TaskSnapshot> found = tasks.Find(id);

        return found.IsError ? PageFallbacks.Failure(found.ErrorsOrEmptyList) : page(found.Value);
    }
}