using ErrorOr;
using Kuroe.ConsoleTui.Diagnostics;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>两种交付的处理：回答点名单个待输入节点、审批一次放行全部，取消与失败都不写成功结果。</summary>
public sealed class PendingCommandHandlerTests
{
    private static readonly PagePath TasksPage = PagePath.Empty.Append(PageNames.Root).Append(PageNames.Tasks);

    [Fact(DisplayName = "只有一个待输入节点时直接读入回答并经端口交付")]
    public void Single_input_node_is_answered_without_picking()
    {
        StubPendingDelivery delivery = new();
        ScriptedInteraction interaction = new([], ["目标内容"]);
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, interaction, output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, "要什么"));

        handler.Execute(TasksPage, PageCommandKind.AnswerPending, task);

        StubPendingDelivery.Delivery call = Assert.Single(delivery.Calls);
        Assert.Equal("answer", call.Kind);
        Assert.Equal("节点甲", call.NodePath);
        Assert.Equal("目标内容", call.Answer);
        Assert.DoesNotContain(CommandLabels.Pick, interaction.Asked);
        Assert.Equal([CommandLabels.AnswerTitle], interaction.Asked);
        Assert.Equal((CommandLabels.Delivered(new TaskId(1)), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "多个待输入节点先点名，点名项给出节点路径与提问")]
    public void Multiple_input_nodes_are_picked_first()
    {
        StubPendingDelivery delivery = new();
        ScriptedInteraction interaction = new([1], ["回答乙"]);
        PendingCommandHandler handler = Handler(delivery, interaction, new RecordingOutput());
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("节点甲", PendingStepKind.Input, "要甲"),
            new PendingStepView("节点乙", PendingStepKind.Input, "要乙"));

        handler.Execute(TasksPage, PageCommandKind.AnswerPending, task);

        Assert.Contains(CommandLabels.Pick, interaction.Asked);
        StubPendingDelivery.Delivery call = Assert.Single(delivery.Calls);
        Assert.Equal("节点乙", call.NodePath);
        Assert.Equal("回答乙", call.Answer);
    }

    [Fact(DisplayName = "点名项同时给出节点路径与提问")]
    public void Pick_items_carry_the_node_path_and_the_question()
    {
        string labeled = CommandLabels.PickItem("节点甲", "要什么");
        string bare = CommandLabels.PickItem("节点乙", null);

        Assert.Contains("节点甲", labeled, StringComparison.Ordinal);
        Assert.Contains("要什么", labeled, StringComparison.Ordinal);
        Assert.Equal("节点乙", bare);
    }

    [Fact(DisplayName = "点名取消即直接返回，不调用交付端口")]
    public void Canceling_the_pick_delivers_nothing()
    {
        StubPendingDelivery delivery = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, interaction, output);
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("节点甲", PendingStepKind.Input, null),
            new PendingStepView("节点乙", PendingStepKind.Input, null));

        handler.Execute(TasksPage, PageCommandKind.AnswerPending, task);

        Assert.Empty(delivery.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "读入回答取消即直接返回，不调用交付端口")]
    public void Canceling_the_answer_delivers_nothing()
    {
        StubPendingDelivery delivery = new();
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, new ScriptedInteraction(), output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, null));

        handler.Execute(TasksPage, PageCommandKind.AnswerPending, task);

        Assert.Empty(delivery.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "空白回答原样交出，由端口的错误承担，且不计成功")]
    public void Blank_answer_goes_to_the_port_and_its_error_is_reported()
    {
        StubPendingDelivery delivery = new();
        delivery.Results.Enqueue([Error.Validation("Task.Answer", "回答内容不能为空。")]);
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, new ScriptedInteraction([], ["   "]), output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, null));

        handler.Execute(TasksPage, PageCommandKind.AnswerPending, task);

        Assert.Equal("   ", Assert.Single(delivery.Calls).Answer);
        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
        Assert.Contains(
            output.Lines,
            line => line.Tone == Tone.Error && line.Text.Contains("回答内容不能为空。", StringComparison.Ordinal));
        Assert.Contains(
            output.Lines,
            line => line.Tone == Tone.Hint && line.Text.Contains(PageNames.Tasks, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "审批不点名，一次批准全部待批准节点")]
    public void Approve_releases_every_pending_node_at_once()
    {
        StubPendingDelivery delivery = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, interaction, output);
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("审批甲", PendingStepKind.Approve, null),
            new PendingStepView("审批乙", PendingStepKind.Approve, null));

        handler.Execute(TasksPage, PageCommandKind.ApprovePending, task);

        StubPendingDelivery.Delivery call = Assert.Single(delivery.Calls);
        Assert.Equal("approve", call.Kind);
        Assert.Equal(new TaskId(1), call.Task);
        Assert.Null(call.NodePath);
        Assert.Empty(interaction.Asked);
        Assert.Equal((CommandLabels.Delivered(new TaskId(1)), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "交付失败写错误行与指引，不写成功结果")]
    public void Failure_writes_the_error_and_the_guidance_only()
    {
        StubPendingDelivery delivery = new();
        delivery.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskPaused, "任务 任务 00000001 已暂停，无法批准。")]);
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, new ScriptedInteraction(), output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("审批甲", PendingStepKind.Approve, null));

        handler.Execute(TasksPage, PageCommandKind.ApprovePending, task);

        Assert.Equal(2, output.Lines.Count);
        Assert.Equal(Tone.Error, output.Lines[0].Tone);
        Assert.Contains(FlowErrorCodes.TaskPaused, output.Lines[0].Text, StringComparison.Ordinal);
        Assert.Equal(Tone.Hint, output.Lines[1].Tone);
        Assert.Contains(PageNames.Tasks, output.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "该页没有正在展示的任务时什么都不做")]
    public void Without_a_task_nothing_happens()
    {
        StubPendingDelivery delivery = new();
        RecordingOutput output = new();
        PendingCommandHandler handler = Handler(delivery, new ScriptedInteraction(), output);

        handler.Execute(TasksPage, PageCommandKind.AnswerPending, null);

        Assert.Empty(delivery.Calls);
        Assert.Empty(output.Lines);
    }

    /// <summary>装配一个交付处理，集中诊断出口写进给定上屏端口。</summary>
    private static PendingCommandHandler Handler(
        IPendingDelivery delivery,
        ScriptedInteraction interaction,
        RecordingOutput output) => new(delivery, interaction, new DiagnosticsReport(output));
}