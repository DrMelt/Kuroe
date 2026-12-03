using ErrorOr;
using Kuroe.ConsoleTui.Diagnostics;
using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>两种交付的处理：待处理节点只取自该页任务快照的待处理项，回答点名后的单个待输入节点，
/// 审批一次放行全部待批准节点。交付结果经集中诊断出口写出，之后由页面循环重载原页面。</summary>
/// <param name="delivery">交付端口。</param>
/// <param name="interaction">交互端口，用于点名与读入回答。</param>
/// <param name="diagnostics">集中诊断出口。</param>
internal sealed class PendingCommandHandler(
    IPendingDelivery delivery,
    IInteractionPort interaction,
    DiagnosticsReport diagnostics) : IPageCommandPort
{
    /// <inheritdoc/>
    public void Execute(PagePath page, PageCommandKind command, TaskSnapshot? task)
    {
        if (task is not { } snapshot)
        {
            return;
        }

        switch (command)
        {
            case PageCommandKind.AnswerPending:
                Answer(snapshot);
                break;

            case PageCommandKind.ApprovePending:
                Report(delivery.Approve(snapshot.Id), snapshot.Id);
                break;
        }
    }

    /// <summary>回答：只有一个待输入节点时直接读入，多于一个时先点名；
    /// 点名与读入回答任一步取消即直接返回，不调用交付端口。</summary>
    private void Answer(TaskSnapshot task)
    {
        PendingStepView[] waiting = [.. task.Pending.Where(step => step.Kind == PendingStepKind.Input)];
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

        Report(delivery.Answer(task.Id, node.Path, answer), task.Id);
    }

    /// <summary>交付结果：成立写出一行结果，失败写出错误行与按错误码给出的指引，失败不写成功结果。</summary>
    private void Report(IReadOnlyList<Error> errors, TaskId task)
    {
        if (errors.Count > 0)
        {
            diagnostics.Delivery(errors);

            return;
        }

        diagnostics.Delivered(CommandLabels.Delivered(task));
    }
}