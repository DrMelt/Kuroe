using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>页内容给出的命令：只按该页任务快照的待处理项给，等待种类决定给哪条命令。</summary>
public sealed class PageViewTests
{
    [Fact(DisplayName = "有待输入节点给回答命令，有待批准节点给批准命令")]
    public void Commands_follow_the_pending_kinds()
    {
        PageView both = PageView.OfTask(
            [],
            TaskSnapshots.Waiting(
                1,
                new PendingStepView("输入", PendingStepKind.Input, null),
                new PendingStepView("审批", PendingStepKind.Approve, null)));

        Assert.Equal([PageCommand.AnswerPending, PageCommand.ApprovePending], both.Commands);

        Assert.Equal(
            [PageCommand.AnswerPending],
            PageView.OfTask([], TaskSnapshots.Waiting(1, new PendingStepView("输入", PendingStepKind.Input, null))).Commands);

        Assert.Equal(
            [PageCommand.ApprovePending],
            PageView.OfTask([], TaskSnapshots.Waiting(1, new PendingStepView("审批", PendingStepKind.Approve, null))).Commands);
    }

    [Fact(DisplayName = "没有待处理项时不给命令，也不带任务快照")]
    public void Settled_tasks_offer_no_commands()
    {
        PageView view = PageView.Text([]);

        Assert.Empty(view.Commands);
        Assert.Null(view.Task);
        Assert.Empty(PageView.OfTask([], TaskSnapshots.Settled(1)).Commands);
    }

    [Fact(DisplayName = "命令文案取自同一文案表")]
    public void Command_labels_come_from_one_table()
    {
        Assert.Equal(CommandLabels.Answer, PageCommand.AnswerPending.Label);
        Assert.Equal(CommandLabels.Approve, PageCommand.ApprovePending.Label);
    }
}