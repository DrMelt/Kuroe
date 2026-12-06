using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Terminal.Gui.Text;
using Xunit;

namespace Kuroe.Console.Tests.Ports;

/// <summary>页内容给出的命令：推进类命令按任务状态与待处理项给，条件与旧入口一致；
/// 改标题与任务进展无关，凡任务概览一律给出；执行页只给可停止的执行。</summary>
public sealed class PageViewTests
{
    [Fact(DisplayName = "有待输入节点给回答命令，有待批准节点给批准命令")]
    public void Commands_follow_the_pending_kinds()
    {
        TaskSnapshot both = TaskSnapshots.Waiting(
            1,
            new PendingStepView("输入", PendingStepKind.Input, null),
            new PendingStepView("审批", PendingStepKind.Approve, null));

        Assert.Equal(
            [
                PageCommand.ApprovePending,
                PageCommand.AnswerPending,
                PageCommand.PauseTask,
                PageCommand.StopTask,
                PageCommand.RenameTask,
            ],
            TaskCommands.Of(both));

        Assert.Contains(
            PageCommand.AnswerPending,
            TaskCommands.Of(TaskSnapshots.Waiting(1, new PendingStepView("输入", PendingStepKind.Input, null))));
        Assert.Contains(
            PageCommand.ApprovePending,
            TaskCommands.Of(TaskSnapshots.Waiting(1, new PendingStepView("审批", PendingStepKind.Approve, null))));
    }

    [Fact(DisplayName = "没有待处理项时不给交付命令，也不带任务快照")]
    public void Settled_tasks_offer_no_delivery_commands()
    {
        PageView view = PageView.Text([]);

        Assert.Empty(view.Commands);
        Assert.Null(view.Task);

        PageView settled = PageView.Text([]) with { Commands = [], Task = TaskSnapshots.With(1, TaskState.Done) };
        Assert.DoesNotContain(settled.Commands, command => command.Kind == PageCommandKind.AnswerPending);
        Assert.DoesNotContain(settled.Commands, command => command.Kind == PageCommandKind.ApprovePending);
    }

    [Fact(DisplayName = "已完成与已终止的任务不再有推进类命令")]
    public void Finished_tasks_offer_no_progress_commands()
    {
        Assert.Equal([PageCommand.RenameTask], TaskCommands.Of(TaskSnapshots.With(1, TaskState.Done)));
        Assert.Equal([PageCommand.RenameTask], TaskCommands.Of(TaskSnapshots.With(1, TaskState.Terminated)));
    }

    [Fact(DisplayName = "暂停的任务只给恢复、重新执行、终止与改标题")]
    public void Paused_tasks_offer_resume_rerun_and_stop()
    {
        TaskSnapshot paused = TaskSnapshots.With(1, TaskState.Paused);

        Assert.Equal(
            [PageCommand.ResumeTask, PageCommand.StopTask, PageCommand.RenameTask],
            TaskCommands.Of(paused));

        TaskSnapshot blocked = TaskSnapshots.With(
            1,
            TaskState.Paused,
            [TaskSnapshots.Blocked("节点甲")]);
        Assert.Equal(
            [PageCommand.ResumeTask, PageCommand.RerunBlocked, PageCommand.StopTask, PageCommand.RenameTask],
            TaskCommands.Of(blocked));
    }

    [Fact(DisplayName = "阻塞且可恢复时给恢复，阻塞一律给重新执行")]
    public void Blocked_tasks_offer_restore_only_when_restorable()
    {
        TaskSnapshot restorable = TaskSnapshots.With(
            1,
            TaskState.Blocked,
            [TaskSnapshots.Blocked("节点甲", canRestore: true)]);

        Assert.Equal(
            [
                PageCommand.ResumeTask,
                PageCommand.RerunBlocked,
                PageCommand.PauseTask,
                PageCommand.StopTask,
                PageCommand.RenameTask,
            ],
            TaskCommands.Of(restorable));

        TaskSnapshot unrestorable = TaskSnapshots.With(
            1,
            TaskState.Blocked,
            [TaskSnapshots.Blocked("节点甲")]);
        Assert.Equal(
            [PageCommand.RerunBlocked, PageCommand.PauseTask, PageCommand.StopTask, PageCommand.RenameTask],
            TaskCommands.Of(unrestorable));
    }

    [Fact(DisplayName = "任务概览一律给改标题，运行中、阻塞、暂停、已完成与已终止都有")]
    public void Every_task_page_offers_the_rename_command()
    {
        Assert.Contains(
            PageCommand.RenameTask,
            TaskCommands.Of(TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, null))));
        Assert.Contains(PageCommand.RenameTask, TaskCommands.Of(TaskSnapshots.With(1, TaskState.Running)));
        Assert.Contains(PageCommand.RenameTask, TaskCommands.Of(TaskSnapshots.With(1, TaskState.Blocked)));
        Assert.Contains(PageCommand.RenameTask, TaskCommands.Of(TaskSnapshots.With(1, TaskState.Paused)));
        Assert.Contains(PageCommand.RenameTask, TaskCommands.Of(TaskSnapshots.With(1, TaskState.Done)));
        Assert.Contains(PageCommand.RenameTask, TaskCommands.Of(TaskSnapshots.With(1, TaskState.Terminated)));

        // 改标题排在推进类命令之后，始终是该页最后一项命令
        Assert.Equal(PageCommand.RenameTask.Kind, TaskCommands.Of(TaskSnapshots.With(1, TaskState.Paused))[^1].Kind);
    }

    [Fact(DisplayName = "运行中的执行可以停止，已收口的执行不能停止")]
    public void Running_executions_can_be_stopped()
    {
        Assert.Equal(
            [PageCommand.StopExecution],
            TaskCommands.OfExecution(TaskSnapshots.Snapshot(7)));

        Assert.Empty(TaskCommands.OfExecution(
            TaskSnapshots.Snapshot(7, Kernel.Execution.Shared.State.ExecutionState.Succeeded)));
    }

    [Fact(DisplayName = "命令文案取自同一文案表")]
    public void Command_labels_come_from_one_table()
    {
        Assert.Equal(CommandLabels.Answer, PageCommand.AnswerPending.Label);
        Assert.Equal(CommandLabels.Approve, PageCommand.ApprovePending.Label);
        Assert.Equal(CommandLabels.Submit, PageCommand.SubmitTask.Label);
        Assert.Equal(CommandLabels.Clear, PageCommand.ClearSettled.Label);
        Assert.Equal(CommandLabels.Rename, PageCommand.RenameTask.Label);
        Assert.Equal(CommandLabels.Pause, PageCommand.PauseTask.Label);
        Assert.Equal(CommandLabels.Resume, PageCommand.ResumeTask.Label);
        Assert.Equal(CommandLabels.Rerun, PageCommand.RerunBlocked.Label);
        Assert.Equal(CommandLabels.StopTask, PageCommand.StopTask.Label);
        Assert.Equal(CommandLabels.StopExecution, PageCommand.StopExecution.Label);
    }

    [Fact(DisplayName = "一页由主内容与详情两块块序列组成，详情可为空")]
    public void A_page_carries_the_two_regions()
    {
        PageView view = new(
            [new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)])],
            [new PageFieldBlock([new PageField("标签", "取值", Tone.Normal)])]);

        Assert.Equal(PageBlockKind.Entries, Assert.Single(view.Main).Kind);
        Assert.Equal(PageBlockKind.Entries, Assert.Single(view.Detail).Kind);
        Assert.Empty(PageView.Text([new ContentLine("只读", Tone.Normal)]).Detail);
        Assert.Empty(new PageView([new PageEntryBlock([])]).Detail);
    }

    [Fact(DisplayName = "字段块按最宽标签对齐，块标题计入行数")]
    public void Field_labels_align_and_the_title_counts()
    {
        PageFieldBlock block = new(
        [
            new PageField("长标签", "甲", Tone.Normal),
            new PageField("短", "乙", Tone.Normal),
        ],
            "概要");
        IReadOnlyList<PageEntry> entries = block.Entries();

        Assert.Equal(3, block.RowCount);
        Assert.Equal(
            entries[0].Text[..entries[0].Text.IndexOf('：')].GetColumns(),
            entries[1].Text[..entries[1].Text.IndexOf('：')].GetColumns());
    }

    [Fact(DisplayName = "初始焦点取主内容、详情区与上下文操作三值，可为空")]
    public void The_initial_focus_is_one_of_three()
    {
        PageView view = PageView.Text([]) with { Focus = PageFocus.Detail };

        Assert.Equal(PageFocus.Detail, view.Focus);
        Assert.Null(PageView.Text([]).Focus);
        Assert.Equal(
            [PageFocus.Main, PageFocus.Detail, PageFocus.Operations],
            Enum.GetValues<PageFocus>());
    }
}