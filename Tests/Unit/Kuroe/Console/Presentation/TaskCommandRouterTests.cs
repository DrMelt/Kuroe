using ErrorOr;
using Kuroe.Console.Diagnostics;
using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>页命令的路由：按标识分派到交付端口或任务动作端口，成功一行结果、失败错误行与指引；
/// 提交任务在一张表单里一次询问全部可填开始端口并再次确认；终止任务再次确认且默认停在保留任务的选项。</summary>
public sealed class TaskCommandRouterTests
{
    private static readonly PagePath TasksPage = PagePath.Empty.Append(PageNames.Root).Append(PageNames.Tasks);

    [Fact(DisplayName = "只有一个待输入节点时直接读入回答并经交付端口交付")]
    public void Single_input_node_is_answered_without_picking()
    {
        StubPendingDelivery delivery = new();
        ScriptedInteraction interaction = new([], ["目标内容"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(delivery, interaction, output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, "要什么"));

        router.Execute(TasksPage, PageCommandKind.AnswerPending, task, null);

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
        TaskCommandRouter router = Router(delivery, interaction, new RecordingOutput());
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("节点甲", PendingStepKind.Input, "要甲"),
            new PendingStepView("节点乙", PendingStepKind.Input, "要乙"));

        router.Execute(TasksPage, PageCommandKind.AnswerPending, task, null);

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
        RecordingOutput output = new();
        TaskCommandRouter router = Router(delivery, new ScriptedInteraction(), output);
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("节点甲", PendingStepKind.Input, null),
            new PendingStepView("节点乙", PendingStepKind.Input, null));

        router.Execute(TasksPage, PageCommandKind.AnswerPending, task, null);

        Assert.Empty(delivery.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "读入回答取消即直接返回，不调用交付端口")]
    public void Canceling_the_answer_delivers_nothing()
    {
        StubPendingDelivery delivery = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(delivery, new ScriptedInteraction(), output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, null));

        router.Execute(TasksPage, PageCommandKind.AnswerPending, task, null);

        Assert.Empty(delivery.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "空白回答原样交出，由端口的错误承担，且不计成功")]
    public void Blank_answer_goes_to_the_port_and_its_error_is_reported()
    {
        StubPendingDelivery delivery = new();
        delivery.Results.Enqueue([Error.Validation("Task.Answer", "回答内容不能为空。")]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(delivery, new ScriptedInteraction([], ["   "]), output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("节点甲", PendingStepKind.Input, null));

        router.Execute(TasksPage, PageCommandKind.AnswerPending, task, null);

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
        TaskCommandRouter router = Router(delivery, interaction, output);
        TaskSnapshot task = TaskSnapshots.Waiting(
            1,
            new PendingStepView("审批甲", PendingStepKind.Approve, null),
            new PendingStepView("审批乙", PendingStepKind.Approve, null));

        router.Execute(TasksPage, PageCommandKind.ApprovePending, task, null);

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
        TaskCommandRouter router = Router(delivery, new ScriptedInteraction(), output);
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView("审批甲", PendingStepKind.Approve, null));

        router.Execute(TasksPage, PageCommandKind.ApprovePending, task, null);

        Assert.Equal(2, output.Lines.Count);
        Assert.Equal(Tone.Error, output.Lines[0].Tone);
        Assert.Contains(FlowErrorCodes.TaskPaused, output.Lines[0].Text, StringComparison.Ordinal);
        Assert.Equal(Tone.Hint, output.Lines[1].Tone);
        Assert.Contains(PageNames.Tasks, output.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "该页没有正在展示的任务时交付类命令什么都不做")]
    public void Without_a_task_the_delivery_commands_do_nothing()
    {
        StubPendingDelivery delivery = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(delivery, new ScriptedInteraction(), output);

        router.Execute(TasksPage, PageCommandKind.AnswerPending, null, null);
        router.Execute(TasksPage, PageCommandKind.ApprovePending, null, null);

        Assert.Empty(delivery.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "暂停、恢复与重新执行各委托动作端口，成功只写一行结果")]
    public void Task_actions_delegate_and_write_one_result_line()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);
        TaskSnapshot task = TaskSnapshots.Settled(1);

        router.Execute(TasksPage, PageCommandKind.PauseTask, task, null);
        router.Execute(TasksPage, PageCommandKind.ResumeTask, task, null);
        router.Execute(TasksPage, PageCommandKind.RerunBlocked, task, null);

        Assert.Equal(["pause", "resume", "rerun"], actions.Calls);
        Assert.Equal(
            [TaskResults.Paused(task.Id), TaskResults.Resumed(task.Id), TaskResults.Rerun(task.Id)],
            output.Lines.Select(line => line.Text));
        Assert.All(output.Lines, line => Assert.Equal(Tone.Success, line.Tone));
    }

    [Fact(DisplayName = "动作失败写错误行与指引，不写成功结果")]
    public void Action_failure_writes_the_error_and_the_guidance()
    {
        StubTaskActions actions = new();
        actions.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskTerminated, "任务已终止。")]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(TasksPage, PageCommandKind.PauseTask, TaskSnapshots.Settled(1), null);

        Assert.Equal(2, output.Lines.Count);
        Assert.Equal(Tone.Error, output.Lines[0].Tone);
        Assert.Equal(Tone.Hint, output.Lines[1].Tone);
        Assert.Contains(PageNames.Tasks, output.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "改标题读入新标题后交给动作端口")]
    public void Rename_reads_the_new_title()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([], ["新标题"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), interaction, output, actions);

        router.Execute(TasksPage, PageCommandKind.RenameTask, TaskSnapshots.Settled(1), null);

        Assert.Equal("新标题", actions.RenamedTitle);
        Assert.Equal(TaskResults.Renamed(new TaskId(1)), Assert.Single(output.Lines).Text);
    }

    [Fact(DisplayName = "改标题取消即不调用动作端口")]
    public void Canceling_the_rename_calls_nothing()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(TasksPage, PageCommandKind.RenameTask, TaskSnapshots.Settled(1), null);

        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "终止任务再次确认，确认后委托动作端口")]
    public void Stopping_a_task_requires_a_second_confirmation()
    {
        StubTaskActions actions = new();
        ScriptedInteraction accepted = new([], [], [true]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), accepted, output, actions);

        router.Execute(TasksPage, PageCommandKind.StopTask, TaskSnapshots.Settled(1), null);

        Assert.Equal(["stopTask"], actions.Calls);
        Assert.Equal([CommandLabels.ConfirmStopTask], accepted.Asked);
        Assert.Equal(TaskResults.StoppedTask(new TaskId(1)), Assert.Single(output.Lines).Text);
    }

    [Fact(DisplayName = "终止任务的确认默认停在保留任务的选项，拒绝后不调用动作端口")]
    public void Rejecting_the_confirmation_keeps_the_task()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(TasksPage, PageCommandKind.StopTask, TaskSnapshots.Settled(1), null);

        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
        Assert.Equal(
            [CommandLabels.ConfirmStopTaskNo, CommandLabels.ConfirmStopTaskYes],
            new Confirmation(CommandLabels.ConfirmStopTaskYes, CommandLabels.ConfirmStopTaskNo).Choices);
        Assert.Equal(Confirmation.DefaultIndex, 0);
    }

    [Fact(DisplayName = "停止单个执行按执行号委托动作端口")]
    public void Stopping_an_execution_uses_the_execution_id()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);
        Kernel.Execution.Shared.State.ExecutionSnapshot execution = TaskSnapshots.Snapshot(7);

        router.Execute(TasksPage, PageCommandKind.StopExecution, null, execution);

        Assert.Equal(["stopExecution"], actions.Calls);
        Assert.Equal(TaskResults.StoppedExecution("执行 #7"), Assert.Single(output.Lines).Text);
    }

    [Fact(DisplayName = "清理已完成与已终止的任务，成功写出一行清理条数")]
    public void Clearing_reports_the_number_of_tasks()
    {
        StubTaskActions actions = new() { ClearedCount = 3 };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(TasksPage, PageCommandKind.ClearSettled, null, null);

        Assert.Equal(["clear"], actions.Calls);
        Assert.Equal(TaskResults.Cleared(3), Assert.Single(output.Lines).Text);
    }

    [Fact(DisplayName = "清理失败写错误行与指引，不写清理条数")]
    public void Clearing_failure_writes_the_error_and_the_guidance()
    {
        StubTaskActions actions = new();
        actions.Results.Enqueue([Error.Validation(FlowErrorCodes.FlowName, "任务数据不可删。")]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(TasksPage, PageCommandKind.ClearSettled, null, null);

        Assert.Equal(["clear"], actions.Calls);
        Assert.Equal(Tone.Error, output.Lines[0].Tone);
        Assert.Contains(FlowErrorCodes.FlowName, output.Lines[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
    }

    [Fact(DisplayName = "暂停、恢复与重新执行失败各写错误行与指引，不写成功结果")]
    public void Task_action_failures_are_reported_per_action()
    {
        StubTaskActions actions = new();
        actions.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskTerminated, "任务已终止。")]);
        actions.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskNotFound, "任务不存在。")]);
        actions.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskPaused, "任务已暂停。")]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(TasksPage, PageCommandKind.PauseTask, TaskSnapshots.Settled(1), null);
        router.Execute(TasksPage, PageCommandKind.ResumeTask, TaskSnapshots.Settled(1), null);
        router.Execute(TasksPage, PageCommandKind.RerunBlocked, TaskSnapshots.Settled(1), null);

        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
        Assert.Equal(6, output.Lines.Count);
        Assert.All(
            output.Lines.Where((_, index) => index % 2 == 0),
            line => Assert.Equal(Tone.Error, line.Tone));
        Assert.All(
            output.Lines.Where((_, index) => index % 2 == 1),
            line => Assert.Equal(Tone.Hint, line.Tone));
    }

    [Fact(DisplayName = "提交任务只把内容端口放进一张表单，固定值、宿主绑定与自动放行的端口不出现在输入里")]
    public void Submit_asks_only_the_content_ports()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], ["目标内容"], [true]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content),
            TaskSnapshots.Port("固定", FlowStartKind.Fixed),
            new FlowStartPortView("宿主", "Text", null, null, null, FlowStartKind.Host, "目标输入"),
            TaskSnapshots.Port("放行", FlowStartKind.Automatic));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        Assert.Equal(["submit"], actions.Calls);
        Assert.Equal(flow, actions.SubmittedFlow);
        (string Title, IReadOnlyList<FormField> Fields) = Assert.Single(interaction.Forms);
        Assert.Equal(CommandLabels.StartInputTitle, Title);
        FormField field = Assert.Single(Fields);
        Assert.Equal("目标", field.Label);
        Assert.True(field.Multiline);
        Assert.False(field.Secret);
        Assert.False(field.Optional);
        Assert.Null(field.Initial);
        Assert.Equal(
            [CommandLabels.PickFlow, CommandLabels.StartInputTitle, CommandLabels.ConfirmSubmit],
            interaction.Asked);
        Assert.Equal(
            [new StartInput(new PortName("目标"), "目标内容")],
            actions.SubmittedInputs?.Values ?? []);

        // 只读端口各写一行次要信息，成功结果排在最后
        Assert.Equal(
            [
                StartPorts.ReadOnlyLines(flow)[0],
                StartPorts.ReadOnlyLines(flow)[1],
                StartPorts.ReadOnlyLines(flow)[2],
            ],
            output.Lines.Take(3).Select(line => line.Text));
        Assert.All(output.Lines.Take(3), line => Assert.Equal(Tone.Hint, line.Tone));
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "多个可填开始端口在同一张表单里按声明顺序一次交出")]
    public void Multiple_content_ports_are_asked_in_one_form()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], ["内容甲", "内容乙"], [true]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("甲", FlowStartKind.Content),
            TaskSnapshots.Port("乙", FlowStartKind.Content),
            TaskSnapshots.Port("固定", FlowStartKind.Fixed));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        (string Title, IReadOnlyList<FormField> Fields) = Assert.Single(interaction.Forms);
        Assert.Equal(CommandLabels.StartInputTitle, Title);
        Assert.Equal(["甲", "乙"], Fields.Select(item => item.Label));
        Assert.All(Fields, item => Assert.True(item.Multiline));
        Assert.Equal(
            [CommandLabels.PickFlow, CommandLabels.StartInputTitle, CommandLabels.ConfirmSubmit],
            interaction.Asked);
        Assert.Equal(
            [
                new StartInput(new PortName("甲"), "内容甲"),
                new StartInput(new PortName("乙"), "内容乙"),
            ],
            actions.SubmittedInputs?.Values ?? []);
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "没有可填开始端口时不打开表单，确认后直接提交")]
    public void Without_content_ports_the_form_is_skipped()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], answers: [], confirmations: [true]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("固定", FlowStartKind.Fixed),
            TaskSnapshots.Port("放行", FlowStartKind.Automatic));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        Assert.Empty(interaction.Forms);
        Assert.Equal([CommandLabels.PickFlow, CommandLabels.ConfirmSubmit], interaction.Asked);
        Assert.Empty(actions.SubmittedInputs?.Values ?? []);
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "带默认值的开始端口把默认值预填进表单字段，直接提交即原样交出默认值")]
    public void Default_port_values_are_prefilled_and_submitted_as_is()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], answers: [], confirmations: [true]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content, "默认目标"));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        // 默认值作为初值交给表单字段，用户不再重打也能提交
        (string _, IReadOnlyList<FormField> Fields) = Assert.Single(interaction.Forms);
        FormField field = Assert.Single(Fields);
        Assert.Equal("默认目标", field.Initial);
        Assert.True(field.Multiline);
        Assert.Equal([CommandLabels.PickFlow, CommandLabels.StartInputTitle, CommandLabels.ConfirmSubmit], interaction.Asked);
        Assert.Equal(
            [new StartInput(new PortName("目标"), "默认目标")],
            actions.SubmittedInputs?.Values ?? []);
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "预填默认值后仍可改写，提交的是改写后的内容")]
    public void Prefilled_default_values_can_be_rewritten()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], ["改写后的目标"], [true]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content, "默认目标"));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        FormField field = Assert.Single(Assert.Single(interaction.Forms).Fields);
        Assert.Equal("默认目标", field.Initial);
        Assert.Equal(
            [new StartInput(new PortName("目标"), "改写后的目标")],
            actions.SubmittedInputs?.Values ?? []);
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "没有默认值的开始端口不给初值，空回答仍按放弃提交处理")]
    public void Ports_without_defaults_get_no_initial_value()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], answers: [], confirmations: [true]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        FormField field = Assert.Single(Assert.Single(interaction.Forms).Fields);
        Assert.Null(field.Initial);
        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "任一可填开始端口为空即放弃提交，不调用动作端口")]
    public void An_empty_content_port_abandons_the_submission()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], ["内容甲", ""], [true]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(TaskSnapshots.Template(
                TaskSnapshots.Port("甲", FlowStartKind.Content),
                TaskSnapshots.Port("乙", FlowStartKind.Content))));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        Assert.Single(interaction.Forms);
        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "提交任务填完后再次确认，拒绝即放弃提交")]
    public void Submit_requires_a_final_confirmation()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new([0], ["目标内容"], [false]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(TaskSnapshots.Template(TaskSnapshots.Port("目标", FlowStartKind.Content))));

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "流程库为空时不询问也不调用动作端口")]
    public void Empty_flow_library_reports_a_guide()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), interaction, output, actions);

        router.Execute(TasksPage, PageCommandKind.SubmitTask, null, null);

        Assert.Empty(interaction.Asked);
        Assert.Empty(actions.Calls);
        Assert.Equal(SubmitGuides.NoFlow, Assert.Single(output.Lines).Text);
    }

    /// <summary>装配一个路由，集中诊断出口写进给定上屏端口。</summary>
    private static TaskCommandRouter Router(
        IPendingDelivery delivery,
        ScriptedInteraction interaction,
        RecordingOutput output,
        ITaskActionPort? actions = null,
        IFlowTemplates? flows = null) =>
        new(
            delivery,
            actions ?? new StubTaskActions(),
            flows ?? new StubFlowTemplates(),
            new StubFlowLibrary(),
            interaction,
            new DiagnosticsReport(output),
            new StubAssistantSessions(),
            new StubCatalogPort(),
            new StubSettingsPort());
}