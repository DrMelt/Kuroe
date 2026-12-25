using ErrorOr;
using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;


using Xunit;

namespace Kuroe.Presentation.Tests;

/// <summary>任务页的内容来源：任务列表给一行一个任务与提交、清理命令，任务概览给执行详情与两个只读页的下级页，
/// 执行详情给停止命令与上游执行，全程以替身查询面驱动、时钟固定。</summary>
public sealed class PageSourceTests
{
    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    [Fact(DisplayName = "主菜单的正文入口可以直接打开对应页面")]
    public void RootPageRowsOpenTheEntries()
    {
        PageDocument view = Content(new StubTaskReader()).Read(PagePath.Empty.Append(PageNames.Root));

        PageEntry[] entries = [.. PageViews.Entries(view).Where(entry => entry.Action is not null)];
        Assert.Equal(PageCatalog.Root().Children.Select(child => child.Key), entries.Select(entry => entry.Action!.Target!.Key));
        Assert.Equal(PageNames.Tasks, entries[1].Action!.Target!.Name);
    }

    [Fact(DisplayName = "回到主菜单时给出当前模型与任务、目录、流程、工具的规模")]
    public void RootPageGivesAnOverviewAfterTheFirstVisit()
    {
        PageSource content = Content(new StubTaskReader(TaskSnapshots.Settled(1)));
        content.Read(PagePath.Empty.Append(PageNames.Root));

        PageDocument view = content.Read(PagePath.Empty.Append(PageNames.Root));

        Assert.Contains(PageViews.Texts(view), line => line.Text == "当前模型：未选择");
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("任务 1 个", StringComparison.Ordinal));
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("流程 0 条", StringComparison.Ordinal));
        Assert.Contains(PageViews.Entries(view), entry => entry.Action?.Target?.Key == PageNames.Tasks);
    }

    [Fact(DisplayName = "回到主菜单时各项读取失败逐条写错误行而不给假零")]
    public void RootPageReportsReadFailures()
    {
        PageSource content = new(FailingClient.Of(new FailingClientPorts
        {
            CatalogReadErrors = [Error.Failure("Stub.Catalog", "目录不可用。")],
            FlowsErrors = [Error.Failure("Stub.Flows", "流程库不可用。")],
            ToolsErrors = [Error.Failure("Stub.Tools", "工具表不可用。")],
            TasksErrors = [Error.Failure("Stub.Tasks", "任务列表不可用。")],
        }));
        content.Read(PagePath.Empty.Append(PageNames.Root));

        PageDocument view = content.Read(PagePath.Empty.Append(PageNames.Root));

        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("目录不可用。", StringComparison.Ordinal) && line.Tone == Tone.Error);
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("流程库不可用。", StringComparison.Ordinal) && line.Tone == Tone.Error);
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("工具表不可用。", StringComparison.Ordinal) && line.Tone == Tone.Error);
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("任务列表不可用。", StringComparison.Ordinal) && line.Tone == Tone.Error);
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text == "当前模型：未选择");
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text.Contains("任务 0 个", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "任务列表只给一张标准表格，行携带打开任务概览的动作，命令为提交与清理")]
    public void TaskListListsEveryTaskAndOffersSubmitAndClear()
    {
        TaskSnapshot first = TaskSnapshots.Settled(1);
        TaskSnapshot second = TaskSnapshots.Settled(2);
        PageSource content = Content(new StubTaskReader(first, second));

        PageDocument view = content.Read(TasksPath());

        PageSegment.Table table = Assert.IsType<PageSegment.Table>(Assert.Single(PageViews.Segments(view)));
        Assert.Equal(["#", "标题", "流程", "进度", "状态", "待处理", "最近"], table.Value.Columns);
        Assert.Equal(2, table.Value.Rows.Count);
        Assert.Equal(
            view.Children.Select(child => child.Key),
            table.Value.Rows.Select(row => row.Action!.Target!.Key));
        Assert.Equal([PageCommand.SubmitTask, PageCommand.ClearSettled], view.Commands);
        Assert.Equal(2, view.Children.Count);
        Assert.All(view.Children, child => Assert.Contains("示例任务", child.Name, StringComparison.Ordinal));
        Assert.Null(view.Context.Task);
        Assert.True(view.WatchesTaskChanges);
    }

    [Fact(DisplayName = "没有任务时给一行提示，命令照旧给出")]
    public void EmptyTaskListStatesItAndKeepsTheCommands()
    {
        PageDocument view = Content(new StubTaskReader()).Read(TasksPath());

        Assert.Equal(TaskList.Empty, Assert.Single(PageViews.Texts(view)).Text);
        Assert.IsType<PageSegment.Text>(Assert.Single(PageViews.Segments(view)));
        Assert.Equal([PageCommand.SubmitTask, PageCommand.ClearSettled], view.Commands);
        Assert.Empty(view.Children);
    }

    [Fact(DisplayName = "任务概览给字段、待处理、阻塞与执行清单，下级页为执行详情与两个只读页")]
    public void OverviewGivesTheFieldsAndTheThreeKindsOfChildren()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Blocked,
            [
                TaskSnapshots.Blocked("节点甲", canRestore: true),
                TaskSnapshots.Step("节点乙", FlowItemState.Done, TaskSnapshots.Execution(7, ExecutionState.Succeeded)),
            ],
            [TaskSnapshots.Snapshot(7)]);
        PageSource content = Content(new StubTaskReader(task));

        PageDocument view = content.Read(TasksPath().Append(PageKeys.Task(task.Id)));

        IReadOnlyList<PageField> fields = PageViews.Fields(view);
        Assert.Contains(fields, field => field.Text.StartsWith("流程：", StringComparison.Ordinal));
        Assert.Contains(fields, field => field.Text == "进度：步骤 2/2 · 0 个执行在跑");
        Assert.Contains(fields, field => field.Text == "当前：—");
        Assert.Contains(fields, field => field.Text.StartsWith("任务键：", StringComparison.Ordinal));
        IReadOnlyList<PageSegment> segments = PageViews.Segments(view);
        Assert.Contains(segments, segment => segment is PageSegment.Table { Title: "阻塞 1 项" });
        Assert.Contains(segments, segment => segment is PageSegment.Table { Title: "执行 1 次" });
        Assert.Equal(task, view.Context.Task);
        Assert.True(view.WatchesTaskChanges);
        Assert.Equal(
            [PageCommand.ResumeTask, PageCommand.PauseTask, PageCommand.StopTask, PageCommand.RenameTask],
            view.Commands);
        Assert.Equal(
            [PageKeys.Execution(new ExecutionId(7)), PageKeys.TreeNode(task.Id), PageKeys.Records(task.Id)],
            view.Children.Select(child => child.Key));
        Assert.Equal(PageNames.NodeTree, view.Children[1].Name);
        Assert.Equal(PageNames.Records, view.Children[2].Name);
        Assert.True(view.Children[1].ReadOnly);
        Assert.True(view.Children[2].ReadOnly);
        Assert.False(view.Children[0].ReadOnly);
        Assert.Equal(Labels.TaskPage(task.Id, task.Title), view.Name);
    }

    [Fact(DisplayName = "任务概览按段序给字段段与待处理、阻塞、执行三个表格段")]
    public void OverviewSplitsTheFieldsFromTheThreeTableSegments()
    {
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("节点丙", PendingStepKind.Input, "要什么")) with
        {
            State = TaskState.Blocked,
            View = TaskSnapshots.View(
                [
                    TaskSnapshots.Blocked("节点甲", canRestore: true),
                    TaskSnapshots.Step("节点乙", FlowItemState.Done, TaskSnapshots.Execution(7, ExecutionState.Succeeded)),
                ]),
            Executions = [TaskSnapshots.Snapshot(7)],
        };
        PageSource content = Content(new StubTaskReader(task));

        PageDocument view = content.Read(TasksPath().Append(PageKeys.Task(task.Id)));

        IReadOnlyList<PageSegment> segments = PageViews.Segments(view);
        Assert.Equal(
            [typeof(PageSegment.Fields), typeof(PageSegment.Table), typeof(PageSegment.Table), typeof(PageSegment.Table)],
            segments.Select(segment => segment.GetType()));
        Assert.Equal(
            ["待处理 1 项", "阻塞 1 项", "执行 1 次"],
            segments.OfType<PageSegment.Table>().Select(segment => segment.Title ?? string.Empty));
        Assert.Equal(
            PageKeys.Execution(TaskSnapshots.Snapshot(7).Id),
            Assert.Single(segments.OfType<PageSegment.Table>()
                .SelectMany(segment => segment.Value.Rows)
                .Select(row => row.Action?.Target?.Key)
                .OfType<string>()));
    }

    [Fact(DisplayName = "执行详情给概要、执行器报告数据、输入取值与过程记录，命令为停止该执行")]
    public void ExecutionDetailGivesTheSummaryAndTheStopCommand()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, TaskSnapshots.Execution(7, ExecutionState.Running))],
            [TaskSnapshots.Snapshot(7)]);
        PageSource content = Content(new StubTaskReader(task));

        PageDocument view = content.Read(
            TasksPath().Append(PageKeys.Task(task.Id)).Append(PageKeys.Execution(new ExecutionId(7))));

        IReadOnlyList<PageTimelineItem> items = PageViews.TimelineItems(view);
        PageTimelineItem summary = Assert.Single(items, item => item.Key == "summary");
        Assert.Contains("节点甲", summary.Body, StringComparison.Ordinal);
        Assert.Contains("轮次", summary.Body, StringComparison.Ordinal);

        // 执行器数据一律来自解码后的报告数据，基础项不按节点种类分支
        PageTimelineItem executor = Assert.Single(items, item => item.Key == "executor");
        Assert.Contains("样例执行信息。", executor.Body, StringComparison.Ordinal);
        Assert.Contains("阶段：成功", executor.Body, StringComparison.Ordinal);
        Assert.Equal("输入取值 0 条", Assert.Single(items, item => item.Key == "inputs").Header);
        Assert.Equal("过程记录 0 条", Assert.Single(items, item => item.Key == "records-empty").Header);
        Assert.Equal([PageCommand.StopExecution], view.Commands);
        Assert.Equal(7, view.Context.Execution?.Id.Value);
        Assert.Equal(task, view.Context.Task);
        Assert.True(view.WatchesTaskChanges);
        Assert.Empty(view.Children);
    }

    [Fact(DisplayName = "继续自其它执行时给出上游执行作为下级页")]
    public void ContinuedExecutionsOfferTheUpstreamPage()
    {
        ExecutionSnapshot upstream = TaskSnapshots.Snapshot(3, ExecutionState.Succeeded);
        ExecutionSnapshot current =
            TaskSnapshots.Snapshot(7) with { ContinuedFrom = upstream.Id };
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Running, [], [upstream, current]);
        PageSource content = Content(new StubTaskReader(task));

        PageDocument view = content.Read(
            TasksPath().Append(PageKeys.Task(task.Id)).Append(PageKeys.Execution(current.Id)));

        PageDescriptor child = Assert.Single(view.Children);
        Assert.Equal(PageKeys.Execution(upstream.Id), child.Key);
        Assert.Contains("执行 #3", child.Name, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "上游执行的执行详情逐级可读，页名带上游执行号，命令按该执行状态给")]
    public void UpstreamExecutionsReadAsDetailsAtAnyDepth()
    {
        ExecutionSnapshot grand = TaskSnapshots.Snapshot(3, ExecutionState.Succeeded);
        ExecutionSnapshot upstream =
            TaskSnapshots.Snapshot(5, ExecutionState.Running) with { ContinuedFrom = grand.Id };
        ExecutionSnapshot current =
            TaskSnapshots.Snapshot(7) with { ContinuedFrom = upstream.Id };
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Running, [], [grand, upstream, current]);
        PageSource content = Content(new StubTaskReader(task));
        PagePath overview = TasksPath().Append(PageKeys.Task(task.Id));

        PageDocument first = content.Read(
            overview.Append(PageKeys.Execution(current.Id)).Append(PageKeys.Execution(upstream.Id)));
        PageDocument second = content.Read(
            overview
                .Append(PageKeys.Execution(current.Id))
                .Append(PageKeys.Execution(upstream.Id))
                .Append(PageKeys.Execution(grand.Id)));

        Assert.DoesNotContain(PageViews.Texts(first), line => line.Text == PageNames.Missing);
        Assert.Contains(
            PageViews.TimelineItems(first),
            item => item.Key == "summary" && item.Body.Contains("节点甲", StringComparison.Ordinal));
        Assert.Contains(PageViews.Texts(first), line => line.Text == "样例执行信息。");
        Assert.Equal(Labels.ExecutionPage(upstream.Id, "节点甲"), first.Name);
        Assert.Equal([PageCommand.StopExecution], first.Commands);
        Assert.Equal(upstream.Id, first.Context.Execution?.Id);
        Assert.Equal(task, first.Context.Task);
        Assert.Equal(PageKeys.Execution(grand.Id), Assert.Single(first.Children).Key);

        // 再进一层上游仍按末级执行标识定位，已收口的执行不给停止命令
        Assert.DoesNotContain(PageViews.Texts(second), line => line.Text == PageNames.Missing);
        Assert.Contains(
            PageViews.TimelineItems(second),
            item => item.Key == "summary" && item.Body.Contains("节点甲", StringComparison.Ordinal));
        Assert.Equal(Labels.ExecutionPage(grand.Id, "节点甲"), second.Name);
        Assert.Empty(second.Commands);
        Assert.Equal(grand.Id, second.Context.Execution?.Id);
        Assert.Empty(second.Children);
    }

    [Fact(DisplayName = "经导航从任务列表进概览、执行详情、上游执行，逐级标题带任务号与执行号，返回逐级还原")]
    public void NavigationWalksDownToUpstreamExecutionsAndBack()
    {
        ExecutionSnapshot upstream = TaskSnapshots.Snapshot(5, ExecutionState.Running);
        ExecutionSnapshot current =
            TaskSnapshots.Snapshot(7) with { ContinuedFrom = upstream.Id };
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Running, [], [upstream, current]);
        PageNavigator navigator = new(Content(new StubTaskReader(task)), PageCatalog.Root());
        string taskName = Labels.TaskPage(task.Id, task.Title);

        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tasks));
        navigator.Enter(navigator.Children.First(child => child.Key == PageKeys.Task(task.Id)));

        Assert.Equal(
            [PageNames.Root, PageNames.Tasks, PageKeys.Task(task.Id)],
            navigator.Path.Keys);
        Assert.Equal(taskName, navigator.Path.Leaf);
        Assert.Contains(PageViews.Fields(navigator.Document!), field => field.Text.StartsWith("任务键：", StringComparison.Ordinal));

        navigator.Enter(navigator.Children.First(child => child.Key == PageKeys.Execution(current.Id)));

        Assert.Equal(
            [PageNames.Root, PageNames.Tasks, PageKeys.Task(task.Id), PageKeys.Execution(current.Id)],
            navigator.Path.Keys);
        Assert.Equal(Labels.ExecutionPage(current.Id, "节点甲"), navigator.Path.Leaf);
        Assert.Equal([PageCommand.StopExecution], navigator.Commands);

        navigator.Enter(navigator.Children.First(child => child.Key == PageKeys.Execution(upstream.Id)));

        Assert.Equal(
            [
                PageNames.Root,
                PageNames.Tasks,
                PageKeys.Task(task.Id),
                PageKeys.Execution(current.Id),
                PageKeys.Execution(upstream.Id),
            ],
            navigator.Path.Keys);
        Assert.Equal(taskName, navigator.Path.Names[2]);
        Assert.Equal(Labels.ExecutionPage(upstream.Id, "节点甲"), navigator.Path.Leaf);
        Assert.Contains(taskName, navigator.Path.Title, StringComparison.Ordinal);
        Assert.Contains(
            PageViews.TimelineItems(navigator.Document!),
            item => item.Key == "summary" && item.Body.Contains("节点甲", StringComparison.Ordinal));

        navigator.Back();
        Assert.Equal(
            [PageNames.Root, PageNames.Tasks, PageKeys.Task(task.Id), PageKeys.Execution(current.Id)],
            navigator.Path.Keys);
        Assert.Equal(Labels.ExecutionPage(current.Id, "节点甲"), navigator.Path.Leaf);
        Assert.Contains(
            PageViews.TimelineItems(navigator.Document!),
            item => item.Key == "summary" && item.Body.Contains("节点甲", StringComparison.Ordinal));

        navigator.Back();
        Assert.Equal([PageNames.Root, PageNames.Tasks, PageKeys.Task(task.Id)], navigator.Path.Keys);
        Assert.Equal(taskName, navigator.Path.Leaf);
        Assert.Contains(PageViews.Fields(navigator.Document!), field => field.Text.StartsWith("任务键：", StringComparison.Ordinal));

        navigator.Back();
        Assert.Equal([PageNames.Root, PageNames.Tasks], navigator.Path.Keys);
        Assert.Equal(PageNames.Tasks, navigator.Path.Leaf);
    }

    [Fact(DisplayName = "节点树与过程记录两个只读页取任务数据，页名取只读页名")]
    public void ReadOnlyPagesNameThemselves()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running)]);
        PageSource content = Content(new StubTaskReader(task));

        PageDocument tree = content.Read(TasksPath().Append(PageKeys.Task(task.Id)).Append(PageKeys.TreeNode(task.Id)));
        PageDocument recordWriter = content.Read(TasksPath().Append(PageKeys.Task(task.Id)).Append(PageKeys.Records(task.Id)));

        Assert.Equal(PageNames.NodeTree, tree.Name);
        PageSegment.Tree treeSegment = Assert.Single(PageViews.Segments(tree).OfType<PageSegment.Tree>());
        Assert.Contains(treeSegment.Value.Roots, root => root.Text.StartsWith("开始端口：", StringComparison.Ordinal));
        Assert.Equal(task, tree.Context.Task);
        Assert.True(tree.WatchesTaskChanges);
        Assert.Equal(PageNames.Records, recordWriter.Name);
        Assert.Contains(PageViews.Texts(recordWriter), line => line.Text == "还没有记录。");
        Assert.Equal(task, recordWriter.Context.Task);
        Assert.True(recordWriter.WatchesTaskChanges);
        Assert.Empty(tree.Commands);
        Assert.Empty(recordWriter.Commands);
    }

    [Fact(DisplayName = "过程记录页用时间线按发生顺序给出全部记录，头部带执行号")]
    public void RecordsPageListsRecordsInOrder()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running)]) with
        {
            RecordEntries =
            [
                new ProcessRecordEntry(
                    TaskSnapshots.Created,
                    ProcessRecordLevel.Information,
                    "思考",
                    "第一段",
                    new ExecutionId(7)),
                new ProcessRecordEntry(
                    TaskSnapshots.Created.AddSeconds(1),
                    ProcessRecordLevel.Warning,
                    "工具",
                    "第二段",
                    new ExecutionId(8)),
            ],
        };
        PageSource content = Content(new StubTaskReader(task));

        PageDocument view = content.Read(
            TasksPath().Append(PageKeys.Task(task.Id)).Append(PageKeys.Records(task.Id)));

        IReadOnlyList<PageTimelineItem> items = PageViews.TimelineItems(view);
        Assert.Equal(2, items.Count);
        Assert.Contains("#0", items[0].Header, StringComparison.Ordinal);
        Assert.Contains(" · 执行 #7 · ", items[0].Header, StringComparison.Ordinal);
        Assert.DoesNotContain("执行 #执行", items[0].Header, StringComparison.Ordinal);
        Assert.Equal("第一段", items[0].Body);
        Assert.Contains("#1", items[1].Header, StringComparison.Ordinal);
        Assert.Contains("警告", items[1].Header, StringComparison.Ordinal);
        Assert.Equal(Tone.Warning, items[1].HeaderTone);
    }

    [Fact(DisplayName = "节点树与过程记录两个只读页的菜单只有刷新与返回")]
    public void ReadOnlyPagesOfferOnlyRefreshAndBack()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running)]);
        PageSource content = Content(new StubTaskReader(task));
        PageDocument overview = content.Read(TasksPath().Append(PageKeys.Task(task.Id)));

        // 只读标记落在内容给出的页面描述上，日后这两页给出命令也不会漏进菜单
        foreach (string name in new[] { PageNames.NodeTree, PageNames.Records })
        {
            PageDescriptor page = overview.Children.First(child => child.Name == name);
            Assert.True(page.ReadOnly);
            Assert.Equal(
                [PageNames.Refresh, PageNames.Back],
                PageMenu.Of(page, [], [PageCommand.RenameTask]).Select(item => item.Label));
        }

        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tasks));
        navigator.Enter(navigator.Children.First(child => child.Key == PageKeys.Task(task.Id)));
        navigator.Enter(navigator.Children.First(child => child.Name == PageNames.NodeTree));

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "执行不存在时错误说明只带一次执行号")]
    public void MissingExecutionReportsExecutionNotFound()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running)],
            [TaskSnapshots.Snapshot(7)]);
        PageSource content = Content(new StubTaskReader(task));

        PageDocument view = content.Read(
            TasksPath().Append(PageKeys.Task(task.Id)).Append(PageKeys.Execution(new ExecutionId(99))));

        PageLine line = Assert.Single(PageViews.Texts(view));
        Assert.Equal(Tone.Error, line.Tone);
        Assert.Equal("没有执行 #99。", line.Text);
    }

    [Fact(DisplayName = "任务不存在时给出错误行，不抛异常")]
    public void MissingTasksGiveAnErrorLine()
    {
        PageSource content = Content(new StubTaskReader());

        PageDocument view = content.Read(TasksPath().Append(new TaskId(42).Value));

        PageLine line = Assert.Single(PageViews.Texts(view));
        Assert.Equal(Tone.Error, line.Tone);
        Assert.Contains("没有任务", line.Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "标识无法定位或页面未接入时给出未接入提示")]
    public void UnreachablePagesSaySo()
    {
        PageSource content = Content(new StubTaskReader());

        Assert.Equal(PageNames.Missing, Assert.Single(PageViews.Texts(content.Read(PagePath.Empty))).Text);
        Assert.Equal(
            PageNames.Missing,
            Assert.Single(PageViews.Texts(content.Read(TasksPath().Append("不是任务键")))).Text);
        // 助手页已接入，没有当前会话时给一行提示；未知入口仍给未接入提示
        Assert.Equal(
            AssistantLines.NoSession,
            Assert.Single(PageViews.Texts(
                content.Read(PagePath.Empty.Append(PageNames.Root).Append(PageNames.Assistant)))).Text);
        Assert.Equal(
            PageNames.Missing,
            Assert.Single(PageViews.Texts(
                content.Read(PagePath.Empty.Append(PageNames.Root).Append("不是入口")))).Text);

        // 概览之下再深一级只认执行标识，其他标识仍给未接入提示
        Assert.Equal(
            PageNames.Missing,
            Assert.Single(PageViews.Texts(content.Read(
                TasksPath()
                    .Append(PageKeys.Task(new TaskId(1)))
                    .Append(PageKeys.Execution(new ExecutionId(7)))
                    .Append("不是执行键")))).Text);
    }

    [Fact(DisplayName = "提交任务的流程选择页用表格列出流程，行打开开始输入页")]
    public void SubmitFlowPageListsFlowsInATable()
    {
        FlowTemplateView first = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content));
        FlowTemplateView second = TaskSnapshots.Template(
            TaskSnapshots.Port("风格", FlowStartKind.Content)) with
        {
            Name = "另一条",
        };
        PageSource content = Content(new StubTaskReader(), new StubFlowTemplates(first, second));

        PageDocument view = content.Read(TasksPath().Append(PageKeys.SubmitTask));

        PageSegment.Table table = Assert.IsType<PageSegment.Table>(Assert.Single(PageViews.Segments(view)));
        Assert.Equal(SubmitLines.Columns, table.Value.Columns);
        Assert.Equal(2, table.Value.Rows.Count);
        Assert.Equal(PageNames.SubmitTask, view.Name);
        Assert.Equal(
            view.Children.Select(child => child.Key),
            table.Value.Rows.Select(row => row.Action!.Target!.Key));
        Assert.All(view.Children, child => Assert.Equal(CommandLabels.StartInputTitle, child.Name));
        Assert.Empty(view.Commands);
    }

    [Fact(DisplayName = "流程库为空时提交任务的流程选择页只给导入指引")]
    public void SubmitFlowPageReportsAnEmptyLibrary()
    {
        PageDocument view = Content(new StubTaskReader()).Read(TasksPath().Append(PageKeys.SubmitTask));

        Assert.Equal(SubmitGuides.NoFlow, Assert.Single(PageViews.Texts(view)).Text);
        Assert.Equal(PageNames.SubmitTask, view.Name);
        Assert.Empty(view.Children);
        Assert.Empty(view.Commands);
    }

    [Fact(DisplayName = "开始输入页按流程给出可填字段与只读项，命令为提交")]
    public void SubmitFormPageGivesTheForm()
    {
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content, "默认目标"),
            new FlowStartPortView("固定", "Text", null, null, "写死的值", FlowStartKind.Fixed, null),
            new FlowStartPortView("宿主", "Text", null, null, null, FlowStartKind.Host, "目标输入"),
            TaskSnapshots.Port("放行", FlowStartKind.Automatic));
        PageSource content = Content(new StubTaskReader(), new StubFlowTemplates(flow));
        string key = PageKeys.Flow(flow.Name, flow.Implementation.Value);

        PageDocument view = content.Read(TasksPath().Append(PageKeys.SubmitTask).Append(key));

        PageForm form = Assert.IsType<PageContent.FormPage>(view.Content).Value;
        Assert.Empty(PageViews.Segments(view));
        Assert.StartsWith(key, form.Key);
        Assert.Equal(FlowLines.Label(flow), form.Title);
        Assert.Equal(SubmitLines.Hint, form.Hint);
        Assert.Equal(PageCommand.SubmitDraft, form.Submit);
        Assert.Equal([PageCommand.SubmitDraft], view.Commands);
        Assert.Equal(CommandLabels.StartInputTitle, view.Name);
        Assert.Equal(4, form.Items.Count);

        FormField field = Assert.IsType<FormField>(form.Items[0]);
        Assert.Equal("目标", field.Label);
        Assert.Equal("默认目标", field.Initial);
        Assert.True(field.Multiline);
        FormValue fixedValue = Assert.IsType<FormValue>(form.Items[1]);
        Assert.Equal(("固定", "写死的值", "固定值"), (fixedValue.Label, fixedValue.Value, fixedValue.Hint));
        FormValue hostValue = Assert.IsType<FormValue>(form.Items[2]);
        Assert.Equal(("宿主", "目标输入", "宿主绑定"), (hostValue.Label, hostValue.Value, hostValue.Hint));
        FormValue automaticValue = Assert.IsType<FormValue>(form.Items[3]);
        Assert.Equal(("放行", "—", "自动放行"), (automaticValue.Label, automaticValue.Value, automaticValue.Hint));
    }

    [Fact(DisplayName = "流程实现标识不匹配时开始输入页给未接入提示")]
    public void SubmitFormPageReportsAMismatchedImplementation()
    {
        FlowTemplateView flow = new(
            "默认",
            null,
            [TaskSnapshots.Port("目标", FlowStartKind.Content)],
            [],
            [],
            new FlowImplementation("graph"));
        PageSource content = Content(new StubTaskReader(), new StubFlowTemplates(flow));

        PageDocument view = content.Read(
            TasksPath().Append(PageKeys.SubmitTask).Append(PageKeys.Flow("默认", "other")));

        Assert.Equal(PageNames.Missing, Assert.Single(PageViews.Texts(view)).Text);
        Assert.Empty(view.Commands);
    }

    [Fact(DisplayName = "开始输入页的流程标识匹配不到流程时给未接入提示")]
    public void SubmitFormPageReportsAnUnknownFlow()
    {
        PageSource content = Content(new StubTaskReader());

        PageDocument view = content.Read(
            TasksPath().Append(PageKeys.SubmitTask).Append(PageKeys.Flow("不存在", "graph")));

        Assert.Equal(PageNames.Missing, Assert.Single(PageViews.Texts(view)).Text);
    }

    /// <summary>任务列表的层级路径。</summary>
    private static PagePath TasksPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Tasks);

    /// <summary>装配一个任务页内容来源，时钟固定，其余端口给空替身。</summary>
    /// <param name="reader">任务查询面替身。</param>
    /// <param name="flows">流程模板替身，没有给出即空库。</param>
    private static PageSource Content(StubTaskReader reader, StubFlowTemplates? flows = null) =>
        new(TestSession.Of(tasks: reader, flows: flows));
}
