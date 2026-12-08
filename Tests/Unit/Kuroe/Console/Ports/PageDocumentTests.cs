using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Ports;

/// <summary>页面文档与页面 ViewModel：文档给出页面 ViewModel、命令、动态下级页、页名与是否关注任务变化，
/// 任务与执行快照只进命令上下文；页面 ViewModel 只表达形态与已备好的内容段，块页面、对话页面与表单页面三态足够；
/// 页面段按形状分字段、文本、表格、树与条目五种，自身不含界面库类型与动作含义。</summary>
public sealed class PageDocumentTests
{
    [Fact(DisplayName = "推进类命令按任务状态与待处理项给出")]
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

    [Fact(DisplayName = "页面文档不承载任务与执行快照，快照只进命令上下文")]
    public void The_document_keeps_snapshots_out_of_the_page_view()
    {
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Done);

        PageDocument document = PageDocument.Text([PageLine.Plain("只读")]) with
        {
            Context = new PageCommandContext { Task = task },
        };

        Assert.Empty(document.Commands);
        Assert.Null(document.Name);
        Assert.False(document.WatchesTaskChanges);
        Assert.Same(task, document.Context.Task);
        Assert.Null(document.Context.Execution);

        // 页面 ViewModel 只有形态与内容段，不持快照
        PageViewModel.BlockPage block = Assert.IsType<PageViewModel.BlockPage>(document.View);
        Assert.Single(block.Segments);
        Assert.Null(typeof(PageDocument).GetProperty("Task"));
        Assert.Null(typeof(PageDocument).GetProperty("Execution"));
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

    [Fact(DisplayName = "块页面的正文是一条按阅读顺序排列的段序列")]
    public void A_block_page_carries_one_segment_sequence()
    {
        PageViewModel.BlockPage page = new(
        [
            new PageSegment.Fields([new PageField("标签", "取值", Tone.Normal)]),
            new PageSegment.Entries([PageEntry.Plain("甲", Tone.Normal)]),
        ]);

        Assert.Equal(2, page.Segments.Count);
        Assert.IsType<PageSegment.Fields>(page.Segments[0]);
        Assert.IsType<PageSegment.Entries>(page.Segments[1]);
        Assert.Single(Assert.IsType<PageViewModel.BlockPage>(PageDocument.Text([PageLine.Plain("只读")]).View).Segments);
    }

    [Fact(DisplayName = "字段段只给标签与取值，段标题计入行数")]
    public void Fields_carry_the_label_and_the_value_and_the_title_counts()
    {
        PageSegment.Fields segment = new(
        [
            new PageField("长标签", "甲", Tone.Normal),
            new PageField("短", "乙", Tone.Normal),
        ])
        {
            Title = "概要",
        };

        // 对齐属于视图排布，段只给标签与取值，不带占位空白
        Assert.Equal(3, segment.RowCount);
        Assert.Equal(
            ["长标签：甲", "短：乙"],
            segment.Values.Select(field => field.Text));
        Assert.Equal(["长标签：甲", "短：乙"], segment.Values.Select(field => field.ToEntry().Text));
    }
}