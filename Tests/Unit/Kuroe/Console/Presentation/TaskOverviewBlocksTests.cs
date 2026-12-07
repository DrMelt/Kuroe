using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>任务概览的展示格式：任务输入保留原始换行进入文本块，待处理、阻塞与执行进入带标题的表格，
/// 执行表的行携带打开执行详情的动作，运行中执行的耗时按当前时刻计算。</summary>
public sealed class TaskOverviewBlocksTests
{
    private static readonly DateTimeOffset Now = TaskSnapshots.Created.AddMinutes(1);

    [Fact(DisplayName = "任务输入进入文本块并保留端口名与原始换行")]
    public void Task_inputs_keep_their_lines()
    {
        TaskSnapshot task = TaskSnapshots.Settled(1) with
        {
            Inputs = new StartInputs([new StartInput(new PortName("目标"), "第一行\n第二行")]),
        };

        IReadOnlyList<IPageBlock> blocks = TaskOverviewBlocks.Blocks(task, Now);
        PageFieldBlock fields = Assert.Single(blocks.OfType<PageFieldBlock>());
        PageTextBlock inputs = Assert.Single(
            blocks.OfType<PageTextBlock>(),
            block => block.Title?.StartsWith("任务输入", StringComparison.Ordinal) == true);

        Assert.DoesNotContain(fields.Fields, field => field.Label.StartsWith("输入", StringComparison.Ordinal));
        Assert.Equal("任务输入 1 项", inputs.Title);
        Assert.Contains(inputs.Lines, line => line.Text == "  目标" && line.Tone == Tone.Hint);
        Assert.Contains(inputs.Lines, line => line.Text == "    第一行" && line.Tone == Tone.Normal);
        Assert.Contains(inputs.Lines, line => line.Text == "    第二行" && line.Tone == Tone.Normal);
    }

    [Fact(DisplayName = "执行表按列列出全部执行，行携带打开执行详情的动作，耗时按当前时刻计算")]
    public void Executions_form_a_table_with_actions_and_live_elapsed()
    {
        TaskSnapshot task = TaskSnapshots.With(
            1,
            TaskState.Running,
            [TaskSnapshots.Step("节点甲", FlowItemState.Running, TaskSnapshots.Execution(7, ExecutionState.Running))],
            [TaskSnapshots.Snapshot(7)]);

        PageTableBlock executions = Assert.Single(
            TaskOverviewBlocks.Blocks(task, Now).OfType<PageTableBlock>(),
            block => block.Title?.StartsWith("执行", StringComparison.Ordinal) == true);
        PageTableRow row = Assert.Single(executions.Table.Rows);

        Assert.Equal("执行 1 次", executions.Title);
        Assert.Equal(["执行", "节点", "轮次", "状态", "活动", "耗时", "失败"], executions.Table.Columns);
        Assert.Equal("#7", row.Cells[0]);
        Assert.Equal("节点甲", row.Cells[1]);
        Assert.Equal("第 1 轮", row.Cells[2]);
        Assert.Equal(Labels.Of(ExecutionState.Running), row.Cells[3]);
        Assert.Equal("—", row.Cells[4]);
        Assert.Equal("1分00秒", row.Cells[5]);
        Assert.Equal("—", row.Cells[6]);
        Assert.Equal(ToneTable.Of(ExecutionState.Running), row.Tone);
        Assert.Equal(PageKeys.Execution(task.Executions[0].Id), row.Action!.Target!.Key);
        Assert.True(executions.ScrollsWithRegion);
    }

    [Fact(DisplayName = "待处理与阻塞各成一张表，行色调为警告色")]
    public void Pending_and_blocked_form_warning_tables()
    {
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("节点甲", PendingStepKind.Input, "要什么")) with
        {
            View = new FlowView(
                "默认",
                "Graph",
                null,
                [],
                [TaskSnapshots.Blocked("节点乙", canRestore: true)],
                []),
        };

        IReadOnlyList<IPageBlock> blocks = TaskOverviewBlocks.Blocks(task, Now);
        PageTableBlock pending = Assert.Single(
            blocks.OfType<PageTableBlock>(),
            block => block.Title?.StartsWith("待处理", StringComparison.Ordinal) == true);
        PageTableBlock blocked = Assert.Single(
            blocks.OfType<PageTableBlock>(),
            block => block.Title?.StartsWith("阻塞", StringComparison.Ordinal) == true);

        Assert.Equal(["节点", "种类", "提问"], pending.Table.Columns);
        Assert.Equal(Tone.Warning, Assert.Single(pending.Table.Rows).Tone);
        Assert.Equal(["节点", "可恢复", "原因"], blocked.Table.Columns);
        Assert.Equal(Tone.Warning, Assert.Single(blocked.Table.Rows).Tone);
        Assert.True(pending.ScrollsWithRegion);
        Assert.True(blocked.ScrollsWithRegion);
    }
}