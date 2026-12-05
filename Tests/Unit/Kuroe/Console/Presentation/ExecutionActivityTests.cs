using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>未收口执行在状态后附当前活动：执行详情、任务概览的执行清单与节点树三处同一拼法，
/// 已收口的执行不带活动，活动为空时只给状态。拼法与文案都取自展示层的同一处。</summary>
public sealed class ExecutionActivityTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 10, 0, TimeSpan.Zero);

    [Fact(DisplayName = "执行详情的状态字段在未收口时附上当前活动")]
    public void Execution_detail_appends_the_activity_while_it_is_live()
    {
        Assert.Contains(
            ExecutionDetailBlocks.Detail(Task("调用工具 file/read"), Snapshot("调用工具 file/read"), Now).Fields,
            field => field.Text == $"状态：{Labels.Of(ExecutionState.Running)}（调用工具 file/read）");
        Assert.Contains(
            ExecutionDetailBlocks.Detail(Task("思考"), Snapshot("思考"), Now).Fields,
            field => field.Text == $"状态：{Labels.Of(ExecutionState.Running)}（思考）");
    }

    [Fact(DisplayName = "已收口的执行即使留有活动也只给状态")]
    public void Settled_executions_drop_the_activity()
    {
        ExecutionSnapshot settled = Snapshot("输出") with
        {
            State = ExecutionState.Succeeded,
            FinishedAt = Now,
        };

        Assert.Contains(
            ExecutionDetailBlocks.Detail(Task("输出"), settled, Now).Fields,
            field => field.Text == $"状态：{Labels.Of(ExecutionState.Succeeded)}");
    }

    [Fact(DisplayName = "任务概览的执行清单在未收口时附上当前活动")]
    public void Overview_execution_list_appends_the_activity()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, Flow("调用工具 git/read", ExecutionState.Running))],
            [Snapshot("调用工具 git/read")]);

        Assert.Contains(
            PageViews.Entries(TaskOverviewBlocks.Blocks(task)),
            entry => entry.Text.Contains(
                $"{Labels.Of(ExecutionState.Running)}（调用工具 git/read）",
                StringComparison.Ordinal));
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
        Assert.Contains(
            PageViews.Entries(TaskOverviewBlocks.Blocks(overview)),
            entry => entry.Text.Contains(Labels.Of(ExecutionState.Running), StringComparison.Ordinal)
                && !entry.Text.Contains('（', StringComparison.Ordinal));
        Assert.Contains(
            PageViews.TreeTexts(TreeNodeLines.Tree(tree, Now)),
            text => text.Contains($"第 1 轮 · {Labels.Of(ExecutionState.Running)} ·", StringComparison.Ordinal));
    }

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