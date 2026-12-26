using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Presentation.Tests.Navigation;

/// <summary>页面控制：由菜单项推进进入、刷新、返回、命令与退出，全部以替身驱动，不再打开页面选择菜单。</summary>
public sealed class PageControllerTests
{
    [Fact(DisplayName = "选中下级页面即进入并触发重绘")]
    public async Task PickingAChildPageEntersIt()
    {
        CountingContent content = new();
        PageController controller = new(content, new ScriptedInteraction(), new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        int readsBefore = content.Reads;
        int changes = 0;
        controller.Changed += () => changes++;

        PageMenuItem tasks = controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks);
        bool exit = await controller.ApplyAsync(tasks, TestContext.Current.CancellationToken);

        Assert.False(exit);
        Assert.Equal(1, changes);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", controller.Navigator.Path.Title);
    }

    [Fact(DisplayName = "从下级页面直接进入主菜单入口时先返回主菜单")]
    public async Task OpeningARootEntryFromANestedPageReturnsToTheRootFirst()
    {
        CountingContent content = new();
        PageController controller = new(content, new ScriptedInteraction(), new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks),
            TestContext.Current.CancellationToken);

        await controller.OpenRootAsync(PageNames.Flows, TestContext.Current.CancellationToken);

        Assert.Equal(
            $"{PageNames.Root}{PagePath.Separator}{PageNames.Flows}",
            controller.Navigator.Path.Title);
    }

    [Fact(DisplayName = "清单条目携带目标页时直接打开目标页")]
    public async Task ActivatingAnEntryOpensItsTarget()
    {
        CountingContent content = new();
        PageController controller = new(content, new ScriptedInteraction(), new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        PageDescriptor tasks = controller.Navigator.Children.First(child => child.Name == PageNames.Tasks);
        PageRowAction action = PageRowAction.Open(tasks);

        bool exit = await controller.ActivateAsync(action, TestContext.Current.CancellationToken);

        Assert.False(exit);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", controller.Navigator.Path.Title);
    }

    [Fact(DisplayName = "条目命令执行后可以进入指定的主菜单入口")]
    public async Task EntryCommandCanEnterARootEntryAfterward()
    {
        CountingContent content = new();
        RecordingCommands commands = new();
        PageController controller = new(content, new ScriptedInteraction(), commands);
        await controller.StartAsync(TestContext.Current.CancellationToken);
        PageRowAction action = PageRowAction.Run(
            new PageCommand(PageCommandKind.SelectSession, "session"),
            PageNames.Flows);

        bool exit = await controller.ActivateAsync(action, TestContext.Current.CancellationToken);

        Assert.False(exit);
        RecordingCommands.Call call = Assert.Single(commands.Calls);
        Assert.Equal("session", call.Subject);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Flows}", controller.Navigator.Path.Title);
    }

    [Fact(DisplayName = "返回回到上级并重读上级内容")]
    public async Task BackReturnsToTheParent()
    {
        CountingContent content = new();
        PageController controller = new(content, new ScriptedInteraction(), new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks),
            TestContext.Current.CancellationToken);
        int readsBefore = content.Reads;

        bool exit = await controller.BackAsync(TestContext.Current.CancellationToken);

        Assert.False(exit);
        Assert.Equal(PageNames.Root, controller.Navigator.Current.Name);
        Assert.Equal(readsBefore + 1, content.Reads);
    }

    [Fact(DisplayName = "刷新动作后重读当前页并保持路径不变")]
    public async Task RefreshKeepsTheCurrentPath()
    {
        CountingContent content = new();
        PageController controller = new(content, new ScriptedInteraction(), new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks),
            TestContext.Current.CancellationToken);
        int readsBefore = content.Reads;

        await controller.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", controller.Navigator.Path.Title);
    }

    [Fact(DisplayName = "重同步会重读主菜单而不改变路径")]
    public async Task ResyncReloadsTheRootPage()
    {
        CountingContent content = new();
        PageController controller = new(content, new ScriptedInteraction(), new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        int readsBefore = content.Reads;

        await controller.ResyncAsync(TestContext.Current.CancellationToken);

        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal(PageNames.Root, controller.Navigator.Path.Title);
    }

    [Fact(DisplayName = "命中命令即交给执行端口，返回后重载当前页且路径不变")]
    public async Task CommandRunsAndReloadsTheSamePage()
    {
        CountingContent content = new() { Commands = [PageCommand.AnswerPending] };
        RecordingCommands commands = new();
        PageController controller = new(content, new ScriptedInteraction(), commands);
        await controller.StartAsync(TestContext.Current.CancellationToken);
        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks),
            TestContext.Current.CancellationToken);
        int readsBefore = content.Reads;

        PageMenuItem answer = controller.Navigator.Menu.First(item => item.Label == CommandLabels.Answer);
        bool exit = await controller.ApplyAsync(answer, TestContext.Current.CancellationToken);

        Assert.False(exit);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}/{PageNames.Tasks}", controller.Navigator.Path.Key);
        RecordingCommands.Call call = Assert.Single(commands.Calls);
        Assert.Equal(PageCommandKind.AnswerPending, call.Command);
    }

    [Fact(DisplayName = "命令结果要求进入目标页时压栈并读取目标页")]
    public async Task ACommandCanEnterATargetPage()
    {
        CountingContent content = new() { Commands = [PageCommand.SubmitTask] };
        RecordingCommands commands = new()
        {
            Outcome = PageCommandOutcome.Enter(new PageDescriptor("目标", "目标", [])),
        };
        PageController controller = new(content, new ScriptedInteraction(), commands);
        await controller.StartAsync(TestContext.Current.CancellationToken);
        PageMenuItem submit = controller.Navigator.Menu.First(item => item.Label == CommandLabels.Submit);

        bool exit = await controller.ApplyAsync(submit, TestContext.Current.CancellationToken);

        Assert.False(exit);
        Assert.Equal("目标", controller.Navigator.Current.Name);
    }

    [Fact(DisplayName = "命令结果要求返回两层时回到上级的上级并重读一次")]
    public async Task ACommandCanReturnTwoLevels()
    {
        CountingContent content = new()
        {
            Commands = [PageCommand.SubmitDraft],
            Children = [new PageDescriptor("子页", "子页", [])],
        };
        RecordingCommands commands = new();
        PageController controller = new(content, new ScriptedInteraction(), commands);
        await controller.StartAsync(TestContext.Current.CancellationToken);
        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks),
            TestContext.Current.CancellationToken);
        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == "子页"),
            TestContext.Current.CancellationToken);
        int reads = content.Reads;
        commands.Outcome = PageCommandOutcome.Back(2);

        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == CommandLabels.SubmitDraft),
            TestContext.Current.CancellationToken);

        Assert.Equal(PageNames.Root, controller.Navigator.Current.Name);
        Assert.Equal(reads + 1, content.Reads);
    }

    [Fact(DisplayName = "带输入的命令把文本交给执行端口并重载当前页")]
    public async Task RunCommandPassesTheTextAndReloads()
    {
        CountingContent content = new() { Commands = [PageCommand.SendMessage] };
        RecordingCommands commands = new();
        PageController controller = new(content, new ScriptedInteraction(), commands);
        await controller.StartAsync(TestContext.Current.CancellationToken);
        int readsBefore = content.Reads;

        await controller.RunCommandAsync(
            PageCommand.SendMessage,
            "直接发送",
            TestContext.Current.CancellationToken);

        Assert.Equal(readsBefore + 1, content.Reads);
        RecordingCommands.Call call = Assert.Single(commands.Calls);
        Assert.Equal(PageCommandKind.SendMessage, call.Command);
        Assert.Equal("直接发送", call.Text);
    }

    [Fact(DisplayName = "退出项先确认，确认后才结束界面")]
    public async Task ExitRequiresASecondConfirmation()
    {
        PageController accepted = new(
            new CountingContent(),
            new ScriptedInteraction([], [], [true]),
            new RecordingCommands());
        await accepted.StartAsync(TestContext.Current.CancellationToken);
        PageMenuItem exit = accepted.Navigator.Menu.First(item => item.Action == PageAction.Exit);

        Assert.True(await accepted.ApplyAsync(exit, TestContext.Current.CancellationToken));

        PageController declined = new(
            new CountingContent(),
            new ScriptedInteraction([], [], [false]),
            new RecordingCommands());
        await declined.StartAsync(TestContext.Current.CancellationToken);
        PageMenuItem kept = declined.Navigator.Menu.First(item => item.Action == PageAction.Exit);

        Assert.False(await declined.ApplyAsync(kept, TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "任务变化只影响正在展示该任务或任务列表的页面")]
    public async Task TaskChangesAffectOnlyTheMatchingPage()
    {
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Running);
        TaskSnapshot other = TaskSnapshots.With(2, TaskState.Running);
        PageController controller = new(
            new TaskPageContent(task),
            new ScriptedInteraction(),
            new RecordingCommands());
        await controller.StartAsync(TestContext.Current.CancellationToken);
        Assert.False(controller.AffectedBy(task.Id));

        await controller.ApplyAsync(
            controller.Navigator.Menu.First(item => item.Label == PageNames.Tasks),
            TestContext.Current.CancellationToken);
        Assert.True(controller.AffectedBy(task.Id));
        Assert.True(controller.AffectedBy(other.Id));

        PageDescriptor page = Assert.Single(controller.Navigator.Children);
        await controller.ActivateAsync(PageRowAction.Open(page), TestContext.Current.CancellationToken);
        Assert.True(controller.AffectedBy(task.Id));
        Assert.False(controller.AffectedBy(other.Id));
    }

    /// <summary>记录读取次数并给出固定命令的内容来源。</summary>
    private sealed class CountingContent : IPageContent
    {
        /// <summary>各页都给出的命令。</summary>
        public IReadOnlyList<PageCommand> Commands { get; set; } = [];

        /// <summary>各页都给出的动态下级页。</summary>
        public IReadOnlyList<PageDescriptor> Children { get; set; } = [];

        /// <summary>内容读取次数。</summary>
        public int Reads { get; private set; }

        /// <inheritdoc/>
        public Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default)
        {
            Reads++;

            return Task.FromResult(PageDocument.Text([new PageLine(path.Title, Tone.Normal)]) with
            {
                Commands = Commands,
                Children = Children,
            });
        }
    }

    /// <summary>任务列表与单个任务页的内容来源：列表关注任何任务变化，任务页有关注的任务快照。</summary>
    private sealed class TaskPageContent(TaskSnapshot task) : IPageContent
    {
        public Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default)
        {
            if (path.Keys.Count == 1)
            {
                return Task.FromResult(PageDocument.Text([new PageLine(PageNames.Root, Tone.Normal)]));
            }

            if (path.Keys.Count == 2)
            {
                PageDescriptor page = new(task.Id.Value, "任务", []);

                return Task.FromResult(new PageDocument(new PageContent.BlockPage(
                    [new PageSegment.Entries([PageEntry.Open("任务", Tone.Normal, page)])]))
                {
                    Children = [page],
                    WatchesTaskChanges = true,
                });
            }

            return Task.FromResult(new PageDocument(new PageContent.BlockPage(
                [new PageSegment.Entries([PageEntry.Plain("任务页", Tone.Normal)])]))
            {
                Context = new PageCommandContext { Task = task },
                WatchesTaskChanges = true,
            });
        }
    }
}
