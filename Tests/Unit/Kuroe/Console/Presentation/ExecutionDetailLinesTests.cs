using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>执行详情的内容构建：概要的模型行取该步骤在任务视图里绑定的模型名，取不到时给占位；
/// 契约端口说明过长时按同一上限截断并标注，短说明原样。</summary>
public sealed class ExecutionDetailLinesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 10, 0, TimeSpan.Zero);

    [Fact(DisplayName = "步骤绑定了模型时概要给该模型名")]
    public void Summary_states_the_model_bound_to_the_step()
    {
        TaskSnapshot task = Task(Step("节点甲") with { Model = "示例模型" });

        IReadOnlyList<ContentLine> lines = ExecutionDetailLines.Of(task, TaskSnapshots.Snapshot(7), Now);

        Assert.Contains(lines, line => line.Text == "模型：示例模型");
    }

    [Fact(DisplayName = "步骤没绑定模型时概要的模型行给占位")]
    public void Summary_places_a_placeholder_without_a_model()
    {
        TaskSnapshot task = Task(Step("节点甲"));

        IReadOnlyList<ContentLine> lines = ExecutionDetailLines.Of(task, TaskSnapshots.Snapshot(7), Now);

        Assert.Contains(lines, line => line.Text == "模型：—");
        Assert.DoesNotContain(lines, line => line.Text.Contains("示例模型", StringComparison.Ordinal));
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

        IReadOnlyList<ContentLine> lines = ExecutionDetailLines.Of(Task(Step("节点甲")), execution, Now);

        Assert.Contains(
            lines,
            line => line.Text == $"  长说明 · Text · Plain · {new string('说', Truncation.PortLimit)}{Truncation.Mark}");
        Assert.Contains(lines, line => line.Text == $"  短说明 · Text · Plain · {ShortText}");
        Assert.DoesNotContain(lines, line => line.Text == $"  短说明 · Text · Plain · {ShortText}{Truncation.Mark}");
    }

    [Fact(DisplayName = "模型节点的执行列出契约端口，非模型节点的执行不列这一节")]
    public void Ports_appear_for_llm_executions_only()
    {
        TaskSnapshot llm = Task(Step("节点甲"));
        TaskSnapshot command = Task(Step("节点甲") with { Kind = "Command" });

        Assert.Contains(
            ExecutionDetailLines.Of(llm, TaskSnapshots.Snapshot(7), Now),
            line => line.Text.Contains("契约端口", StringComparison.Ordinal));
        Assert.DoesNotContain(
            ExecutionDetailLines.Of(command, TaskSnapshots.Snapshot(7), Now),
            line => line.Text.Contains("契约端口", StringComparison.Ordinal));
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