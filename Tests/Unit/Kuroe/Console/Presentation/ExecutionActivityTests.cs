using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>当前活动在任务概览的执行清单与节点树中与状态分列或附在状态后，执行详情用独立的活动项。
/// 已收口的执行不给活动，活动为空时给占位。拼法与文案都取自展示层的同一处。</summary>
public sealed class ExecutionActivityTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 10, 0, TimeSpan.Zero);

    [Fact(DisplayName = "执行详情的时间线概要分开给出状态与当前活动，活动完整")]
    public void Execution_detail_shows_state_and_the_full_activity()
    {
        PageTimelineItem summary = Summary(Task("调用工具 file/read"), Snapshot("调用工具 file/read"));

        Assert.Contains(Labels.Of(ExecutionState.Running), summary.Body, StringComparison.Ordinal);
        Assert.Contains("活动", summary.Body, StringComparison.Ordinal);
        Assert.Contains("调用工具 file/read", summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, summary.Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "已收口的执行不给活动")]
    public void Settled_executions_drop_the_activity()
    {
        ExecutionSnapshot settled = Snapshot("活动甲") with
        {
            State = ExecutionState.Succeeded,
            FinishedAt = Now,
        };

        PageTimelineItem summary = Summary(Task("活动甲"), settled);

        Assert.Contains(Labels.Of(ExecutionState.Succeeded), summary.Body, StringComparison.Ordinal);
        Assert.Contains("活动", summary.Body, StringComparison.Ordinal);
        Assert.Contains("—", summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("活动甲", summary.Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "任务概览的执行表把状态与当前活动分列")]
    public void Overview_execution_list_appends_the_activity()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, Flow("调用工具 git/read", ExecutionState.Running))],
            [Snapshot("调用工具 git/read")]);

        PageSegment.Table executions = Executions(task, Now);
        PageTableRow row = Assert.Single(executions.Value.Rows);

        Assert.Equal(Labels.Of(ExecutionState.Running), row.Cells[3]);
        Assert.Equal("调用工具 git/read", row.Cells[4]);
    }

    [Fact(DisplayName = "节点树的执行节点在未收口时附上当前活动")]
    public void Node_tree_execution_rows_append_the_activity()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, Flow("输出", ExecutionState.Running))],
            [Snapshot("输出")]);

        Assert.Contains(
            PageViews.TreeTexts(TreeNodeLines.Tree(task, Now)),
            text => text.Contains(
                $"{Labels.Of(ExecutionState.Running)}（输出）",
                StringComparison.Ordinal));
    }

    [Fact(DisplayName = "活动为空时三处都只给状态")]
    public void Empty_activity_leaves_the_state_alone()
    {
        TaskSnapshot overview = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, Flow(null, ExecutionState.Running))],
            [Snapshot(null)]);
        TaskSnapshot tree = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, Flow(null, ExecutionState.Running))],
            [Snapshot(null)]);

        Assert.Equal(Labels.Of(ExecutionState.Running), Labels.Activity(ExecutionState.Running, null));
        Assert.Equal(Labels.Of(ExecutionState.Running), Labels.Activity(ExecutionState.Running, string.Empty));
        PageTimelineItem summary = Summary(Task(string.Empty), Snapshot(string.Empty));
        Assert.Contains("活动", summary.Body, StringComparison.Ordinal);
        Assert.Contains("—", summary.Body, StringComparison.Ordinal);
        PageTableRow row = Assert.Single(Executions(overview, Now).Value.Rows);
        Assert.Equal(Labels.Of(ExecutionState.Running), row.Cells[3]);
        Assert.Equal("—", row.Cells[4]);
        Assert.DoesNotContain("（", row.Cells[3], StringComparison.Ordinal);
        Assert.Contains(
            PageViews.TreeTexts(TreeNodeLines.Tree(tree, Now)),
            text => text.Contains($"第 1 轮 · {Labels.Of(ExecutionState.Running)} ·", StringComparison.Ordinal));
    }

    /// <summary>执行详情时间线的概要项。</summary>
    /// <param name="task">任务快照。</param>
    /// <param name="execution">执行快照。</param>
    private static PageTimelineItem Summary(TaskSnapshot task, ExecutionSnapshot execution) =>
        Assert.Single(
            PageViews.TimelineItems(new ExecutionDetail(TestPresentations.Catalog()).Segments(task, execution, Now)),
            item => item.Key == "summary");

    /// <summary>概览里的执行表，按分区标题定位。</summary>
    /// <param name="task">任务快照。</param>
    /// <param name="now">当前时刻。</param>
    private static PageSegment.Table Executions(TaskSnapshot task, DateTimeOffset now) =>
        Assert.Single(
            TaskOverview.Segments(task, now).OfType<PageSegment.Table>(),
            block => block.Title?.StartsWith("执行", StringComparison.Ordinal) == true);

    /// <summary>一个展示用执行，过程记录给出的当前活动由用例给出。</summary>
    /// <param name="progress">当前活动，可为空。</param>
    private static FlowExecutionView Flow(string? progress, ExecutionState state) =>
        new(7, state, progress, []) { Round = 1, CreatedAt = TaskSnapshots.Created, StartedAt = TaskSnapshots.Created };

    /// <summary>一个执行快照，过程记录给出的当前活动由用例给出。</summary>
    /// <param name="progress">当前活动，可为空。</param>
    private static ExecutionSnapshot Snapshot(string? progress) =>
        TaskSnapshots.Snapshot(7) with { Progress = progress ?? string.Empty };

    /// <summary>执行详情所属的任务快照，流程只有一个运行中的步骤，执行记在它的执行列表里。</summary>
    /// <param name="progress">该执行的当前活动。</param>
    private static TaskSnapshot Task(string progress) =>
        TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, Flow(progress, ExecutionState.Running))],
            [Snapshot(progress)]);
}