using ErrorOr;
using Kuroe.ConsoleTui.Diagnostics;
using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页命令的路由：按命令标识分派，回答与批准交给交付端口，任务类命令交给任务动作端口。
/// 成功只写一行结果，失败写错误行与按错误码给出的指引，全部经集中诊断出口写出；
/// 提交任务、改标题与终止任务在此读入与再确认，领域规则不在这一层。</summary>
/// <param name="delivery">等待型节点的交付端口。</param>
/// <param name="actions">任务动作端口。</param>
/// <param name="flows">流程模板目录的只读入口。</param>
/// <param name="interaction">交互端口，用于点名、读入与再确认。</param>
/// <param name="diagnostics">集中诊断出口。</param>
internal sealed class TaskCommandRouter(
    IPendingDelivery delivery,
    ITaskActionPort actions,
    IFlowTemplates flows,
    IInteractionPort interaction,
    DiagnosticsReport diagnostics) : IPageCommandPort
{
    /// <inheritdoc/>
    public void Execute(PagePath page, PageCommandKind command, TaskSnapshot? task, ExecutionSnapshot? execution)
    {
        switch (command)
        {
            case PageCommandKind.SubmitTask:
                Submit();

                return;

            case PageCommandKind.ClearSettled:
                Clear();

                return;

            case PageCommandKind.StopExecution:
                if (execution is { } snapshot)
                {
                    StopExecution(snapshot.Id);
                }

                return;

            case PageCommandKind.AnswerPending:
                Answer(task);

                return;

            case PageCommandKind.ApprovePending:
                Approve(task);

                return;
        }

        if (task is { } current)
        {
            OnTask(current, command);
        }
    }

    /// <summary>任务动作：改标题、暂停、恢复、重新执行与终止。</summary>
    private void OnTask(TaskSnapshot task, PageCommandKind command)
    {
        switch (command)
        {
            case PageCommandKind.RenameTask:
                Rename(task);
                break;

            case PageCommandKind.PauseTask:
                Result(actions.Pause(task.Id), TaskResults.Paused(task.Id));
                break;

            case PageCommandKind.ResumeTask:
                Result(actions.Resume(task.Id), TaskResults.Resumed(task.Id));
                break;

            case PageCommandKind.RerunBlocked:
                Result(actions.Rerun(task.Id), TaskResults.Rerun(task.Id));
                break;

            case PageCommandKind.StopTask:
                StopTask(task.Id);
                break;
        }
    }

    /// <summary>回答：只有一个待输入节点时直接读入，多于一个时先点名；任一步取消即直接返回，不调用端口。</summary>
    private void Answer(TaskSnapshot? task)
    {
        if (task is not { } snapshot)
        {
            return;
        }

        PendingStepView[] waiting = [.. snapshot.Pending.Where(step => step.Kind == PendingStepKind.Input)];
        if (waiting.Length == 0)
        {
            return;
        }

        PendingStepView node = waiting[0];
        if (waiting.Length > 1)
        {
            MenuChoice<PendingStepView> picked = interaction.Choose(
                CommandLabels.Pick,
                waiting,
                step => CommandLabels.PickItem(step.Path, step.Question),
                waiting[0]);
            if (picked.Canceled)
            {
                return;
            }

            node = picked.Value;
        }

        if (interaction.AskMultiline(CommandLabels.AnswerTitle) is not { } answer)
        {
            return;
        }

        Result(delivery.Answer(snapshot.Id, node.Path, answer), CommandLabels.Delivered(snapshot.Id));
    }

    /// <summary>批准：一次放行全部待批准节点，不点名任何节点。</summary>
    private void Approve(TaskSnapshot? task)
    {
        if (task is { } snapshot)
        {
            Result(delivery.Approve(snapshot.Id), CommandLabels.Delivered(snapshot.Id));
        }
    }

    /// <summary>改任务标题：读入新标题后交给动作端口。</summary>
    private void Rename(TaskSnapshot task)
    {
        if (interaction.Ask(CommandLabels.RenameTitle) is not { } title)
        {
            return;
        }

        Result(actions.Rename(task.Id, title), TaskResults.Renamed(task.Id));
    }

    /// <summary>终止整个任务不可恢复，选择后再次确认，默认停在保留任务的选项。</summary>
    private void StopTask(TaskId task)
    {
        if (!interaction.Confirm(
            CommandLabels.ConfirmStopTask,
            CommandLabels.ConfirmStopTaskYes,
            CommandLabels.ConfirmStopTaskNo))
        {
            return;
        }

        Result(actions.StopTask(task), TaskResults.StoppedTask(task));
    }

    /// <summary>停止单个执行，成功时写出一行结果。</summary>
    private void StopExecution(ExecutionId execution) =>
        Result(actions.StopExecution(execution), TaskResults.StoppedExecution(execution.ToString()));

    /// <summary>清理已完成与已终止的任务。</summary>
    private void Clear()
    {
        ErrorOr<IReadOnlyList<TaskId>> cleared = actions.ClearSettled();
        if (cleared.IsError)
        {
            diagnostics.Failed(cleared.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(TaskResults.Cleared(cleared.Value.Count));
    }

    /// <summary>提交任务：先选流程，再按开始端口种类分成可填的多行输入与只读行，填完再次确认。</summary>
    private void Submit()
    {
        IReadOnlyList<FlowTemplateView> templates = flows.All();
        if (templates.Count == 0)
        {
            diagnostics.Result(SubmitGuides.NoFlow);

            return;
        }

        MenuChoice<FlowTemplateView> picked = interaction.Choose(
            CommandLabels.PickFlow,
            templates,
            template => template.Label,
            templates[0]);
        if (picked.Canceled)
        {
            return;
        }

        FlowTemplateView flow = picked.Value;
        if (flow.Implementation is null)
        {
            diagnostics.Result(SubmitGuides.NoImplementation);

            return;
        }

        // 固定值、宿主绑定与自动放行的端口不需填写，只作只读行呈现
        foreach (string line in StartPorts.ReadOnlyLines(flow))
        {
            diagnostics.Note(line);
        }

        if (AskInputs(flow) is not { } inputs)
        {
            return;
        }

        ErrorOr<TaskSnapshot> submitted = actions.Submit(flow, inputs);
        if (submitted.IsError)
        {
            diagnostics.Failed(submitted.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(TaskResults.Submitted(submitted.Value));
    }

    /// <summary>按开始端口询问内容输入，默认值作为初始内容预填；固定值、宿主绑定与自动放行的端口只作只读行。
    /// 内容端口全部填完才出现提交项，任一回答取消即放弃提交，最后再确认整个提交。</summary>
    private StartInputs? AskInputs(FlowTemplateView flow)
    {
        IReadOnlyList<StartPortLine> editable = StartPorts.Editable(flow);
        List<StartInput> values = [];
        foreach (StartPortLine line in editable)
        {
            if (!TryAsk(line, out StartInput input))
            {
                return null;
            }

            values.Add(input);
        }

        return interaction.Confirm(
            CommandLabels.ConfirmSubmit,
            CommandLabels.ConfirmSubmitYes,
            CommandLabels.ConfirmSubmitNo)
            ? new StartInputs(values)
            : null;
    }

    /// <summary>读入一个开始端口的内容，端口声明默认值时把默认值预填进多行输入，取消时返回假。</summary>
    private bool TryAsk(StartPortLine line, out StartInput input)
    {
        input = default;
        FlowStartPortView port = line.Port;
        string label = $"{CommandLabels.StartInputTitle}：{port.Name}";
        if (interaction.AskMultiline(label, port.Default) is not { } text)
        {
            return false;
        }

        input = new StartInput(new PortName(port.Name), text);

        return true;
    }

    /// <summary>动作结果：成立写出一行结果，失败写出错误行与指引。</summary>
    private void Result(ErrorOr<Success> result, string success)
    {
        if (result.IsError)
        {
            diagnostics.Failed(result.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(success);
    }

    /// <summary>交付结果：返回的错误集合为空即成立。</summary>
    private void Result(IReadOnlyList<Error> errors, string success)
    {
        if (errors.Count == 0)
        {
            diagnostics.Result(success);

            return;
        }

        diagnostics.Failed(errors);
    }
}

/// <summary>提交任务的两条提前收场提示，文案只在这里出现。</summary>
internal static class SubmitGuides
{
    /// <summary>流程库为空。</summary>
    public const string NoFlow = "流程库为空，先在「流程」菜单导入流程。";

    /// <summary>流程没有实现标识。</summary>
    public const string NoImplementation = "流程没有实现标识，不能提交。";
}