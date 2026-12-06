using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>任务进度的展示文案：步骤前沿、在跑执行数与当前活动取同一处拼法，没有活动时给占位。</summary>
public sealed class TaskProgressTextTests
{
    [Fact(DisplayName = "步骤前沿与在跑执行数取自任务快照")]
    public void Progress_comes_from_the_task_snapshot()
    {
        TaskSnapshot task = Running();

        Assert.Equal("步骤 1/2", TaskProgressText.Steps(task));
        Assert.Equal("步骤 1/2 · 1 个执行在跑", TaskProgressText.WithLive(task));
    }

    [Fact(DisplayName = "当前活动取第一个有活动的在跑执行，带上节点与活动")]
    public void Activity_comes_from_the_first_live_execution_with_progress()
    {
        TaskSnapshot task = Running();

        Assert.Equal("节点甲 · 思考", TaskProgressText.Activity(task));
        Assert.Equal(("节点甲 · 思考", Tone.Running), TaskProgressText.Current(task));
    }

    [Fact(DisplayName = "没有在跑活动时当前活动给占位")]
    public void Empty_activity_gets_a_placeholder()
    {
        TaskSnapshot task = TaskSnapshots.Settled(1);

        Assert.Null(TaskProgressText.Activity(task));
        Assert.Equal(("—", Tone.Hint), TaskProgressText.Current(task));
    }

    /// <summary>一个两步任务，第一步已完成，第二步有执行在跑并给出活动。</summary>
    private static TaskSnapshot Running() =>
        TaskSnapshots.With(
            1,
            TaskState.Running,
            [
                TaskSnapshots.Step("制定计划", FlowItemState.Done),
                TaskSnapshots.Step("实施", FlowItemState.Running, TaskSnapshots.Execution(7, ExecutionState.Running)),
            ],
            [TaskSnapshots.Snapshot(7) with { Progress = "思考" }]) with
        {
            LiveExecutions = 1,
        };
}