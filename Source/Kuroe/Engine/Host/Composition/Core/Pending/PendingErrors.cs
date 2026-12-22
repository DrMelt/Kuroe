using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Composition.Pending;

/// <summary>等待型节点的错误构造。</summary>
public static class PendingErrors
{
    /// <summary>对话任务里没有可回话的执行节点，一问一答无从收口。</summary>
    public static Error NoDialogueTarget() => Error.Validation(FlowErrorCodes.TaskAsk, "任务里没有可回话的执行节点。");

    /// <summary>本轮判定出来前对话先行收口或阻塞，对话无法继续。</summary>
    public static Error DialogueSettled(TaskState state) =>
        Error.Conflict(
            FlowErrorCodes.TaskAsk,
            $"对话{(state == TaskState.Paused ? "已暂停" : state == TaskState.Done ? "已完成" : state == TaskState.Terminated ? "已终止" : state == TaskState.Blocked ? "已阻塞" : "执行中")}，无法继续对话。");

    /// <summary>本轮对话的执行没有成功收口，失败原因随错误带回。</summary>
    public static Error RoundFailed(IReadOnlyList<string> failures) => Error.Failure(FlowErrorCodes.TaskAsk,
        failures.Count > 0 ? string.Join("；", failures) : "本轮对话没有收口。");

    /// <summary>回答内容为空，不构成输入。</summary>
    public static Error EmptyAnswer() => Error.Validation(FlowErrorCodes.TaskAnswerEmpty, "回答内容不能为空。");

    /// <summary>该任务没有停在给定等待种类的节点。</summary>
    public static Error NoAwaiting(TaskId task, PendingKind kind) => kind == PendingKind.Approve
        ? Error.Validation(FlowErrorCodes.TaskApprove, $"{task} 没有等待批准的审批节点。")
        : Error.Validation(FlowErrorCodes.TaskAnswer, $"{task} 没有等待回答的输入节点。");

    /// <summary>任务已终止，外部输入无处交付。</summary>
    public static Error Terminated(TaskId task, PendingKind kind) => kind == PendingKind.Approve
        ? Error.Conflict(FlowErrorCodes.TaskApprove, $"{task} 已终止，无法批准。")
        : Error.Conflict(FlowErrorCodes.TaskAnswer, $"{task} 已终止，无法回答。");

    /// <summary>任务已暂停，外部输入要等恢复后再交付。</summary>
    public static Error Paused(TaskId task, PendingKind kind) => kind == PendingKind.Approve
        ? Error.Conflict(FlowErrorCodes.TaskPaused, $"{task} 已暂停，无法批准。")
        : Error.Conflict(FlowErrorCodes.TaskPaused, $"{task} 已暂停，无法回答。");

    /// <summary>多个节点等待回答，必须指定节点路径。</summary>
    public static Error AmbiguousInput(TaskId task, int count) => Error.Validation(
        FlowErrorCodes.TaskAnswerAmbiguous, $"{task} 有 {count} 个输入节点等待回答，请指定节点路径。");

    /// <summary>该节点没有等待回答的输入。</summary>
    public static Error NoAwaitingNode(string nodePath) => Error.Validation(
        FlowErrorCodes.TaskAnswer, $"节点「{nodePath}」没有等待回答的输入。");
}
