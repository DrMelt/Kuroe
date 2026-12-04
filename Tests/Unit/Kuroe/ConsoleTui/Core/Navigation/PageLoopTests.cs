using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>页面的一次轮次：给出菜单、推进导航、命令后重载当前页、重绘并按到达顺序逐行冲刷通知，全部以替身驱动。</summary>
public sealed class PageLoopTests
{
    [Fact(DisplayName = "选中下级页面即进入并重绘")]
    public void Picking_a_child_page_enters_it_and_redraws()
    {
        RecordingOutput output = new();
        CountingContent content = new();
        ScriptedInteraction interaction = new(ChildIndex(PageNames.Tasks));
        PageLoop loop = new(content, interaction, new NoticeQueue(output), new RecordingCommands());
        loop.Start();
        int redraws = 0;
        int readsBefore = content.Reads;

        bool exit = loop.Step(() => redraws++);

        Assert.False(exit);
        Assert.Equal(1, redraws);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", loop.Navigator.Path.Title);
    }

    [Fact(DisplayName = "取消在非主菜单等同返回上级并重绘上级标题")]
    public void Cancel_outside_the_root_returns_to_the_parent()
    {
        RecordingOutput output = new();
        CountingContent content = new();
        ScriptedInteraction interaction = new();
        PageLoop loop = new(content, interaction, new NoticeQueue(output), new RecordingCommands());
        loop.Start();
        loop.Navigator.Enter(loop.Navigator.Current.Children[0]);
        int redraws = 0;
        string? redrawnTitle = null;

        bool exit = loop.Step(() =>
        {
            redraws++;
            redrawnTitle = loop.Navigator.Path.Title;
        });

        Assert.False(exit);
        Assert.Equal(PageNames.Root, loop.Navigator.Current.Name);
        Assert.Equal(1, redraws);
        Assert.Equal(PageNames.Root, redrawnTitle);
    }

    [Fact(DisplayName = "取消在主菜单经再次确认后退出且不重绘")]
    public void Cancel_at_the_root_exits_without_redrawing()
    {
        RecordingOutput output = new();
        PageLoop loop = new(
            new CountingContent(),
            new ScriptedInteraction([], [], [true]),
            new NoticeQueue(output),
            new RecordingCommands());
        loop.Start();
        int redraws = 0;

        Assert.True(loop.Step(() => redraws++));
        Assert.Equal(0, redraws);
    }

    [Fact(DisplayName = "退出要求再次确认，拒绝即留在主菜单并重绘")]
    public void Exit_requires_a_second_confirmation()
    {
        RecordingOutput output = new();
        ScriptedInteraction declined = new([], [], [false]);
        PageLoop loop = new(
            new CountingContent(),
            declined,
            new NoticeQueue(output),
            new RecordingCommands());
        loop.Start();
        int redraws = 0;

        bool exit = loop.Step(() => redraws++);

        Assert.False(exit);
        Assert.Equal(1, redraws);
        Assert.Equal(PageNames.Root, loop.Navigator.Current.Name);
        Assert.Equal([PageNames.Select, PageNames.ConfirmExit], declined.Asked);
    }

    [Fact(DisplayName = "退出项同样经再次确认，确认后才结束界面")]
    public void The_exit_item_asks_before_leaving()
    {
        CountingContent content = new();
        ScriptedInteraction accepted = new([ExitIndex()], [], [true]);
        PageLoop loop = new(content, accepted, new NoticeQueue(new RecordingOutput()), new RecordingCommands());
        loop.Start();

        Assert.True(loop.Step(() => { }));
        Assert.Equal(PageNames.ConfirmExit, accepted.Asked[^1]);

        ScriptedInteraction declined = new([ExitIndex()], [], [false]);
        PageLoop kept = new(new CountingContent(), declined, new NoticeQueue(new RecordingOutput()), new RecordingCommands());
        kept.Start();

        Assert.False(kept.Step(() => { }));
    }

    [Fact(DisplayName = "刷新动作后重绘并保持标题不变")]
    public void Refresh_redraws_and_keeps_the_title()
    {
        RecordingOutput output = new();
        CountingContent content = new();
        ScriptedInteraction interaction = new(RefreshIndex());
        PageLoop loop = new(content, interaction, new NoticeQueue(output), new RecordingCommands());
        loop.Start();
        loop.Navigator.Enter(loop.Navigator.Current.Children.First(child => child.Name == PageNames.Tasks));
        int redraws = 0;
        int readsBefore = content.Reads;

        bool exit = loop.Step(() => redraws++);

        Assert.False(exit);
        Assert.Equal(1, redraws);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", loop.Navigator.Path.Title);
    }

    [Fact(DisplayName = "命令项排在刷新之后、返回之前")]
    public void Command_items_sit_between_refresh_and_back()
    {
        CountingContent content = new() { Commands = [PageCommand.AnswerPending, PageCommand.ApprovePending] };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        Assert.Equal(
            [PageNames.Refresh, CommandLabels.Answer, CommandLabels.Approve, PageNames.Back],
            navigator.Menu.Select(item => item.Label));
        Assert.All(
            navigator.Menu.Where(item => item.Action == PageAction.Command),
            item => Assert.NotNull(item.Command));
    }

    [Fact(DisplayName = "只读页不给命令，仍只有刷新与返回")]
    public void Read_only_pages_never_offer_commands()
    {
        CountingContent content = new() { Commands = [PageCommand.AnswerPending] };
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.ReadOnly));

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "命中命令即交给执行端口，返回后重载当前页且路径不变")]
    public void Command_runs_and_reloads_the_same_page()
    {
        CountingContent content = new() { Commands = [PageCommand.AnswerPending] };
        RecordingCommands commands = new();
        PageLoop loop = new(
            content,
            new ScriptedInteraction(CommandIndex(PageNames.Tasks, CommandLabels.Answer, PageCommand.AnswerPending)),
            new NoticeQueue(new RecordingOutput()),
            commands);
        loop.Navigator.Enter(loop.Navigator.Current.Children.First(child => child.Name == PageNames.Tasks));
        int readsBefore = content.Reads;
        int redraws = 0;

        bool exit = loop.Step(() => redraws++);

        Assert.False(exit);
        Assert.Equal(1, redraws);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", loop.Navigator.Path.Title);
        RecordingCommands.Call call = Assert.Single(commands.Calls);
        Assert.Equal(PageCommandKind.AnswerPending, call.Command);
        Assert.Equal($"{PageNames.Root}/{PageNames.Tasks}", call.Page.Key);
    }

    [Fact(DisplayName = "命令执行时带上该页正展示的任务与执行快照")]
    public void Command_carries_the_snapshots_on_view()
    {
        CountingContent content = new()
        {
            Commands = [PageCommand.StopExecution],
            Execution = TaskSnapshots.Snapshot(9),
        };
        RecordingCommands commands = new();
        PageLoop loop = new(
            content,
            new ScriptedInteraction(CommandIndex(PageNames.Tasks, CommandLabels.StopExecution, PageCommand.StopExecution)),
            new NoticeQueue(new RecordingOutput()),
            commands);
        loop.Navigator.Enter(loop.Navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        loop.Step(() => { });

        RecordingCommands.Call call = Assert.Single(commands.Calls);
        Assert.Equal(PageCommandKind.StopExecution, call.Command);
        Assert.Equal(9, call.Execution?.Id.Value);
    }

    [Fact(DisplayName = "命令交付后不再可用的命令随重载消失")]
    public void Commands_that_no_longer_apply_disappear_after_reload()
    {
        CountingContent content = new() { Commands = [PageCommand.AnswerPending] };
        RecordingCommands commands = new() { After = () => content.Commands = [] };
        PageLoop loop = new(
            content,
            new ScriptedInteraction(CommandIndex(PageNames.Tasks, CommandLabels.Answer, PageCommand.AnswerPending)),
            new NoticeQueue(new RecordingOutput()),
            commands);
        loop.Navigator.Enter(loop.Navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        loop.Step(() => { });

        Assert.DoesNotContain(loop.Navigator.Menu, item => item.Action == PageAction.Command);
    }

    [Fact(DisplayName = "每轮只冲刷一行通知，其余按到达顺序留到后续轮次")]
    public void Step_flushes_one_notice_per_round_in_arrival_order()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        notices.Enqueue(new Notice("第一条", Tone.Hint));
        notices.Enqueue(new Notice("第二条", Tone.Warning));
        notices.Enqueue(new Notice("第三条", Tone.Error));
        PageLoop loop = new(
            new CountingContent(),
            new ScriptedInteraction(RefreshIndex(), RefreshIndex(), RefreshIndex()),
            notices,
            new RecordingCommands());
        loop.Start();
        loop.Navigator.Enter(loop.Navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        loop.Step(() => { });
        Assert.Equal(["第一条"], output.Lines.Select(line => line.Text));
        Assert.Equal(2, notices.Pending);

        loop.Step(() => { });
        Assert.Equal(["第一条", "第二条"], output.Lines.Select(line => line.Text));
        Assert.Equal(1, notices.Pending);

        loop.Step(() => { });
        Assert.Equal(["第一条", "第二条", "第三条"], output.Lines.Select(line => line.Text));
        Assert.Equal(0, notices.Pending);
    }

    [Fact(DisplayName = "队列为空时轮次不写出通知")]
    public void Step_without_queued_notices_writes_nothing()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        PageLoop loop = new(
            new CountingContent(),
            new ScriptedInteraction(RefreshIndex()),
            notices,
            new RecordingCommands());
        loop.Start();
        loop.Navigator.Enter(loop.Navigator.Current.Children.First(child => child.Name == PageNames.Tasks));

        loop.Step(() => { });

        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "退出前冲刷剩余通知")]
    public void Drain_flushes_the_remaining_notices()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        notices.Enqueue(new Notice("第一条", Tone.Hint));
        notices.Enqueue(new Notice("第二条", Tone.Error));
        PageLoop loop = new(
            new CountingContent(),
            new ScriptedInteraction([], [], [true]),
            notices,
            new RecordingCommands());
        loop.Start();

        Assert.True(loop.Step(() => { }));
        loop.Drain();

        Assert.Equal(0, notices.Pending);
        Assert.Equal(["第一条", "第二条"], output.Lines.Select(line => line.Text));
    }

    /// <summary>主菜单里某个下级页面的菜单序号。</summary>
    private static int ChildIndex(string name)
    {
        PageDescriptor root = PageCatalog.Root();

        return root.Children.ToList().FindIndex(child => child.Name == name);
    }

    /// <summary>主菜单里退出项的菜单序号。</summary>
    private static int ExitIndex()
    {
        PageDescriptor root = PageCatalog.Root();

        return PageMenu.Of(root, root.Children, []).ToList().FindIndex(item => item.Action == PageAction.Exit);
    }

    /// <summary>任务页里刷新项的菜单序号，主菜单不给刷新，刷新只在非主菜单出现。</summary>
    private static int RefreshIndex()
    {
        PageDescriptor tasks = PageCatalog.Root().Children.First(child => child.Name == PageNames.Tasks);

        return PageMenu.Of(tasks, tasks.Children, []).ToList().FindIndex(item => item.Action == PageAction.Refresh);
    }

    /// <summary>进入某个下级页面后，命名命令的菜单序号，命令集合与用例给出的内容来源一致。</summary>
    private static int CommandIndex(string page, string label, PageCommand command)
    {
        PageDescriptor target = PageCatalog.Root().Children.First(child => child.Name == page);
        IReadOnlyList<PageMenuItem> menu = PageMenu.Of(target, target.Children, [command]);

        return menu.ToList().FindIndex(item => item.Label == label);
    }

    /// <summary>记录读取次数并给出固定命令与快照的内容来源。</summary>
    private sealed class CountingContent : IPageContent
    {
        /// <summary>各页都给出的命令。</summary>
        public IReadOnlyList<PageCommand> Commands { get; set; } = [];

        /// <summary>各页都给出的执行快照。</summary>
        public Kuroe.Kernel.Execution.Shared.State.ExecutionSnapshot? Execution { get; set; }

        /// <summary>内容读取次数。</summary>
        public int Reads { get; private set; }

        /// <inheritdoc/>
        public PageView Read(PagePath path)
        {
            Reads++;

            return new PageView([new ContentLine(path.Title, Tone.Normal)])
            {
                Commands = Commands,
                Execution = Execution,
            };
        }
    }
}