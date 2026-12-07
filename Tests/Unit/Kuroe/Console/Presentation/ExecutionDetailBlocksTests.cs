using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>执行详情的内容构建：概要字段块的模型行取该步骤在任务视图里绑定的模型名，取不到时给占位；
/// 契约端口说明过长时按同一上限截断并标注，短说明原样；契约端口条目块只为模型节点出现。</summary>
public sealed class ExecutionDetailBlocksTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 10, 0, TimeSpan.Zero);

    [Fact(DisplayName = "步骤绑定了模型时概要给该模型名")]
    public void Summary_states_the_model_bound_to_the_step()
    {
        TaskSnapshot task = Task(Step("节点甲") with { Model = "示例模型" });

        Assert.Contains(
            PageViews.Fields([ExecutionDetailBlocks.Detail(task, TaskSnapshots.Snapshot(7), Now)]),
            field => field.Text == "模型：示例模型");
    }

    [Fact(DisplayName = "步骤没绑定模型时概要的模型行给占位")]
    public void Summary_places_a_placeholder_without_a_model()
    {
        TaskSnapshot task = Task(Step("节点甲"));

        IReadOnlyList<PageField> fields =
            PageViews.Fields([ExecutionDetailBlocks.Detail(task, TaskSnapshots.Snapshot(7), Now)]);

        Assert.Contains(fields, field => field.Text == "模型：—");
        Assert.DoesNotContain(fields, field => field.Text.Contains("示例模型", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "契约端口的长说明截断并标注，短说明原样")]
    public void Long_port_descriptions_are_truncated_and_short_ones_stay_as_they_are()
    {
        string longText = new('说', Truncation.PortLimit + 5);
        const string ShortText = "简短说明";
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            null,
            [Port("长说明", longText), Port("短说明", ShortText)]);

        IReadOnlyList<IPageBlock> blocks = ExecutionDetailBlocks.Of(Task(Step("节点甲")), execution);
        PageTableBlock ports = Assert.Single(
            blocks.OfType<PageTableBlock>(),
            block => block.Title?.StartsWith("契约端口", StringComparison.Ordinal) == true);

        Assert.Contains(
            ports.Table.Rows,
            row => row.Cells[0] == "长说明"
                && row.Cells[3] == $"{new string('说', Truncation.PortLimit)}{Truncation.Mark}");
        Assert.Contains(ports.Table.Rows, row => row.Cells[0] == "短说明" && row.Cells[3] == ShortText);
        Assert.DoesNotContain(
            ports.Table.Rows,
            row => row.Cells[0] == "短说明" && row.Cells[3] == $"{ShortText}{Truncation.Mark}");
        Assert.True(ports.ScrollsWithRegion);
    }

    [Fact(DisplayName = "模型节点的执行列出契约端口，非模型节点的执行不列这一块")]
    public void Ports_appear_for_llm_executions_only()
    {
        TaskSnapshot llm = Task(Step("节点甲"));
        TaskSnapshot command = Task(Step("节点甲") with { Kind = "Command" });

        Assert.Contains(
            ExecutionDetailBlocks.Of(llm, TaskSnapshots.Snapshot(7)).OfType<PageEntryBlock>(),
            block => block.Title?.Contains("契约端口", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(
            ExecutionDetailBlocks.Of(command, TaskSnapshots.Snapshot(7)).OfType<PageEntryBlock>(),
            block => block.Title?.Contains("契约端口", StringComparison.Ordinal) == true);
    }

    [Fact(DisplayName = "执行详情按块序给出输入取值、契约端口与过程记录，失败并入概要字段")]
    public void The_blocks_follow_the_documented_order()
    {
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(7, ExecutionState.Failed) with
        {
            Failures = ["失败一"],
        };

        IReadOnlyList<IPageBlock> blocks = ExecutionDetailBlocks.Of(Task(Step("节点甲")), execution);

        Assert.Equal(
            [PageBlockKind.Entries, PageBlockKind.Entries, PageBlockKind.Text, PageBlockKind.Text],
            blocks.Select(block => block.Kind));
        Assert.Equal("输入取值 0 条", ((PageEntryBlock)blocks[0]).Title);
        Assert.Equal("契约端口 0 个", ((PageEntryBlock)blocks[1]).Title);
        Assert.Equal("失败 1 条", ((PageTextBlock)blocks[2]).Title);
        Assert.Equal("过程记录", ((PageTextBlock)blocks[3]).Title);
        Assert.Contains(
            PageViews.Fields([ExecutionDetailBlocks.Detail(Task(Step("节点甲")), execution, Now)]),
            field => field.Text == "失败：1 条");
    }

    [Fact(DisplayName = "输入取值进入表格，内容超长时截断并标注")]
    public void Inputs_form_a_table_with_truncated_content()
    {
        string longText = new('值', Truncation.ValueLimit + 5);
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            [
                new ExecutionInputValue(new ExecutionPortName("目标"), longText, "静态"),
                new ExecutionInputValue(new ExecutionPortName("仓库"), "路径", "绑定"),
            ]);

        IReadOnlyList<IPageBlock> blocks = ExecutionDetailBlocks.Of(Task(Step("节点甲")), execution);
        PageTableBlock inputs = Assert.Single(
            blocks.OfType<PageTableBlock>(),
            block => block.Title?.StartsWith("输入取值", StringComparison.Ordinal) == true);

        Assert.Equal(["来源", "端口", "内容"], inputs.Table.Columns);
        Assert.Contains(
            inputs.Table.Rows,
            row => row.Cells[0] == "静态"
                && row.Cells[1] == "目标"
                && row.Cells[2] == $"{new string('值', Truncation.ValueLimit)}{Truncation.Mark}");
        Assert.Contains(inputs.Table.Rows, row => row.Cells[0] == "绑定" && row.Cells[2] == "路径");
        Assert.True(inputs.ScrollsWithRegion);
    }

    [Fact(DisplayName = "失败说明进入独立文本块并保留原始换行")]
    public void Failures_form_their_own_text_block()
    {
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(7, ExecutionState.Failed) with
        {
            Failures = ["第一行\n第二行", "另一条"],
        };

        IReadOnlyList<IPageBlock> blocks = ExecutionDetailBlocks.Of(Task(Step("节点甲")), execution);
        PageTextBlock failures = Assert.Single(
            blocks.OfType<PageTextBlock>(),
            block => block.Title?.StartsWith("失败", StringComparison.Ordinal) == true);

        Assert.Equal("失败 2 条", failures.Title);
        Assert.Contains(failures.Lines, line => line.Text == "  第一行" && line.Tone == Tone.Error);
        Assert.Contains(failures.Lines, line => line.Text == "    第二行" && line.Tone == Tone.Error);
        Assert.Contains(failures.Lines, line => line.Text == "  另一条" && line.Tone == Tone.Error);
    }

    /// <summary>一个要交回的契约端口。</summary>
    /// <param name="name">端口名。</param>
    /// <param name="description">端口说明。</param>
    private static ExecutionOutputPort Port(string name, string description) =>
        new(new ExecutionPortName(name), ExecutionPortKind.Text, Required: true, CarriesTrigger: false, description);

    /// <summary>执行详情所属的任务快照，流程只有一个步骤。</summary>
    /// <param name="step">流程步骤。</param>
    private static TaskSnapshot Task(FlowStepView step) =>
        TaskSnapshots.With(1, TaskState.Running, [step], [TaskSnapshots.Snapshot(7)]);

    /// <summary>一个运行中的步骤，路径与标签取同一名字，执行号 7 记在它的执行列表里。</summary>
    /// <param name="path">步骤路径。</param>
    private static FlowStepView Step(string path) =>
        TaskSnapshots.Step(path, FlowItemState.Running, TaskSnapshots.Execution(7, ExecutionState.Running));
}