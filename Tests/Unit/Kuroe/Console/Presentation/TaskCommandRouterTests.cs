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
/// 提交任务进入流程选择页，开始输入提交成功回到任务列表，失败停留并写错误；终止任务再次确认且默认停在保留任务的选项。</summary>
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

        router.Execute(PageCommandKind.AnswerPending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.AnswerPending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.AnswerPending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.AnswerPending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.AnswerPending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.ApprovePending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.ApprovePending, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.AnswerPending, new PageCommandContext { Page = TasksPage });
        router.Execute(PageCommandKind.ApprovePending, new PageCommandContext { Page = TasksPage });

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

        router.Execute(PageCommandKind.PauseTask, new PageCommandContext { Page = TasksPage, Task = task });
        router.Execute(PageCommandKind.ResumeTask, new PageCommandContext { Page = TasksPage, Task = task });
        router.Execute(PageCommandKind.RerunBlocked, new PageCommandContext { Page = TasksPage, Task = task });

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

        router.Execute(PageCommandKind.PauseTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });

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

        router.Execute(PageCommandKind.RenameTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });

        Assert.Equal("新标题", actions.RenamedTitle);
        Assert.Equal(TaskResults.Renamed(new TaskId(1)), Assert.Single(output.Lines).Text);
    }

    [Fact(DisplayName = "改标题取消即不调用动作端口")]
    public void Canceling_the_rename_calls_nothing()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(PageCommandKind.RenameTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });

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

        router.Execute(PageCommandKind.StopTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });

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

        router.Execute(PageCommandKind.StopTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });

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

        router.Execute(PageCommandKind.StopExecution, new PageCommandContext { Page = TasksPage, Execution = execution });

        Assert.Equal(["stopExecution"], actions.Calls);
        Assert.Equal(TaskResults.StoppedExecution("执行 #7"), Assert.Single(output.Lines).Text);
    }

    [Fact(DisplayName = "清理已完成与已终止的任务，成功写出一行清理条数")]
    public void Clearing_reports_the_number_of_tasks()
    {
        StubTaskActions actions = new() { ClearedCount = 3 };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);

        router.Execute(PageCommandKind.ClearSettled, new PageCommandContext { Page = TasksPage });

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

        router.Execute(PageCommandKind.ClearSettled, new PageCommandContext { Page = TasksPage });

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

        router.Execute(PageCommandKind.PauseTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });
        router.Execute(PageCommandKind.ResumeTask, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });
        router.Execute(PageCommandKind.RerunBlocked, new PageCommandContext { Page = TasksPage, Task = TaskSnapshots.Settled(1) });

        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
        Assert.Equal(6, output.Lines.Count);
        Assert.All(
            output.Lines.Where((_, index) => index % 2 == 0),
            line => Assert.Equal(Tone.Error, line.Tone));
        Assert.All(
            output.Lines.Where((_, index) => index % 2 == 1),
            line => Assert.Equal(Tone.Hint, line.Tone));
    }

    [Fact(DisplayName = "提交任务只进入流程选择页，不读交互也不调用动作端口")]
    public void Submit_opens_the_flow_picker()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            interaction,
            output,
            actions,
            new StubFlowTemplates(flow));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitTask, new PageCommandContext { Page = TasksPage });

        Assert.Equal(PageCommandDisposition.Enter, outcome.Disposition);
        Assert.Equal(PageKeys.SubmitTask, outcome.Target?.Key);
        Assert.Empty(interaction.Asked);
        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "开始输入提交成功后回到任务列表并覆盖全部可填端口")]
    public void Submit_draft_succeeds_and_returns_to_the_task_list()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("甲", FlowStartKind.Content),
            TaskSnapshots.Port("乙", FlowStartKind.Content),
            TaskSnapshots.Port("固定", FlowStartKind.Fixed));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            new ScriptedInteraction(),
            output,
            actions,
            new StubFlowTemplates(flow));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = FormPage(flow), Task = null, Execution = null, Values = ["内容甲", "内容乙"] });

        Assert.Equal(PageCommandDisposition.Back, outcome.Disposition);
        Assert.Equal(2, outcome.Levels);
        Assert.Equal(flow, actions.SubmittedFlow);
        Assert.Equal(
            [new StartInput(new PortName("甲"), "内容甲"), new StartInput(new PortName("乙"), "内容乙")],
            actions.SubmittedInputs?.Values ?? []);
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "没有可填开始端口时表单值可为空，提交直接成功")]
    public void Without_content_ports_the_form_values_are_empty()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("固定", FlowStartKind.Fixed),
            TaskSnapshots.Port("放行", FlowStartKind.Automatic));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            new ScriptedInteraction(),
            output,
            actions,
            new StubFlowTemplates(flow));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = FormPage(flow), Task = null, Execution = null, Values = [] });

        Assert.Equal(PageCommandDisposition.Back, outcome.Disposition);
        Assert.Empty(actions.SubmittedInputs?.Values ?? []);
        Assert.Equal(Tone.Success, output.Lines[^1].Tone);
    }

    [Fact(DisplayName = "任一可填开始端口为空时停留并给错误，不调用动作端口")]
    public void An_empty_content_port_stays_on_the_form()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("甲", FlowStartKind.Content),
            TaskSnapshots.Port("乙", FlowStartKind.Content));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            new ScriptedInteraction(),
            output,
            actions,
            new StubFlowTemplates(flow));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = FormPage(flow), Task = null, Execution = null, Values = ["内容甲", ""] });

        Assert.Equal(PageCommandDisposition.Stay, outcome.Disposition);
        Assert.Empty(actions.Calls);
        (string Text, Tone Tone) error = Assert.Single(output.Lines);
        Assert.Equal(Tone.Error, error.Tone);
        Assert.Contains("乙", error.Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "表单值与开始端口数量不一致时停留并给错误")]
    public void A_value_count_mismatch_stays_on_the_form()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("甲", FlowStartKind.Content),
            TaskSnapshots.Port("乙", FlowStartKind.Content));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            new ScriptedInteraction(),
            output,
            actions,
            new StubFlowTemplates(flow));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = FormPage(flow), Task = null, Execution = null, Values = ["只有一项"] });

        Assert.Equal(PageCommandDisposition.Stay, outcome.Disposition);
        Assert.Empty(actions.Calls);
        Assert.Equal(Tone.Error, Assert.Single(output.Lines).Tone);
    }

    [Fact(DisplayName = "流程实现标识不匹配时停留并给错误")]
    public void A_mismatched_implementation_stays()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        FlowTemplateView flow = new(
            "默认",
            null,
            [TaskSnapshots.Port("目标", FlowStartKind.Content)],
            [],
            [],
            new FlowImplementation("graph"),
            FlowPageShapes.Block,
            []);
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            new ScriptedInteraction(),
            output,
            actions,
            new StubFlowTemplates(flow));
        PagePath page = TasksPage.Append(PageKeys.SubmitTask).Append(PageKeys.Flow(flow.Name, "other"));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = page, Task = null, Execution = null, Values = ["内容"] });

        Assert.Equal(PageCommandDisposition.Stay, outcome.Disposition);
        Assert.Empty(actions.Calls);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Error);
    }

    [Fact(DisplayName = "流程标识匹配不到流程时停留并给错误")]
    public void An_unknown_flow_stays()
    {
        StubTaskActions actions = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), new ScriptedInteraction(), output, actions);
        PagePath page = TasksPage.Append(PageKeys.SubmitTask).Append(PageKeys.Flow("不存在", "graph"));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = page, Task = null, Execution = null, Values = [] });

        Assert.Equal(PageCommandDisposition.Stay, outcome.Disposition);
        Assert.Empty(actions.Calls);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Error);
    }

    [Fact(DisplayName = "动作端口拒绝提交时停留并写错误行")]
    public void A_rejected_submission_stays()
    {
        StubTaskActions actions = new();
        actions.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskInput, "输入不成立。")]);
        RecordingOutput output = new();
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content));
        TaskCommandRouter router = Router(
            new StubPendingDelivery(),
            new ScriptedInteraction(),
            output,
            actions,
            new StubFlowTemplates(flow));

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitDraft, new PageCommandContext { Page = FormPage(flow), Task = null, Execution = null, Values = ["内容"] });

        Assert.Equal(PageCommandDisposition.Stay, outcome.Disposition);
        Assert.Equal(Tone.Error, output.Lines[0].Tone);
    }

    [Fact(DisplayName = "流程库为空时提交任务仍进入流程选择页，不写通知")]
    public void An_empty_flow_library_still_opens_the_picker()
    {
        StubTaskActions actions = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new StubPendingDelivery(), interaction, output, actions);

        PageCommandOutcome outcome = router.Execute(PageCommandKind.SubmitTask, new PageCommandContext { Page = TasksPage });

        Assert.Equal(PageCommandDisposition.Enter, outcome.Disposition);
        Assert.Empty(interaction.Asked);
        Assert.Empty(actions.Calls);
        Assert.Empty(output.Lines);
    }

    /// <summary>开始输入页的层级路径：任务、提交任务与流程标识。</summary>
    /// <param name="flow">流程模板。</param>
    private static PagePath FormPage(FlowTemplateView flow) =>
        TasksPage.Append(PageKeys.SubmitTask).Append(PageKeys.Flow(flow.Name, flow.Implementation.Value));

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