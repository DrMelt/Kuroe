namespace Kuroe.Kernel.TaskModel.Contract;

/// <summary>流程与任务侧的错误码，宿主按码给可操作指引。</summary>
public static class FlowErrorCodes
{
    /// <summary>任务号不存在。</summary>
    public const string TaskNotFound = "Task.NotFound";

    /// <summary>执行号不存在。</summary>
    public const string ExecutionNotFound = "Execution.NotFound";

    /// <summary>提交的开始输入与开始端口不一致。</summary>
    public const string TaskInput = "Task.Input";

    /// <summary>流程名不存在。</summary>
    public const string FlowNotFound = "Flow.NotFound";

    /// <summary>不可用的流程名或实现冲突。</summary>
    public const string FlowAssembly = "Flow.Assembly";

    /// <summary>流程条目库或流程文件不是合法 JSON 或结构不符。</summary>
    public const string FlowFormat = "Flow.Format";

    /// <summary>流程文件或配置目录读取失败。</summary>
    public const string FlowRead = "Flow.Read";

    /// <summary>流程文件写入失败。</summary>
    public const string FlowWrite = "Flow.Write";

    /// <summary>流程名为空或重复。</summary>
    public const string FlowName = "Flow.Name";

    /// <summary>流程条目不合法：名称与标签的写位置、形状与取值。</summary>
    public const string FlowEntry = "Flow.Entry";

    /// <summary>端口名不合法。</summary>
    public const string FlowPort = "Flow.Port";

    /// <summary>流程条目组合不满足推进依赖的不变量。</summary>
    public const string FlowComposition = "Flow.Composition";

    /// <summary>命令里的文件参数无法解析为路径。</summary>
    public const string FlowInvalidPath = "Flow.InvalidPath";

    /// <summary>流程快照恢复失败。</summary>
    public const string FlowRestore = "Flow.Restore";

    /// <summary>任务已暂停，不能交付外部输入或发起推进动作。</summary>
    public const string TaskPaused = "Task.Paused";

    /// <summary>对话轮次没有可收口的执行节点或对话无法继续。</summary>
    public const string TaskAsk = "Task.Ask";

    /// <summary>任务没有等待批准的审批节点，或已终止无法批准。</summary>
    public const string TaskApprove = "Task.Approve";

    /// <summary>任务没有等待回答的输入节点，或该节点没有等待回答的输入。</summary>
    public const string TaskAnswer = "Task.Answer";

    /// <summary>任务没有可重新执行的阻塞步骤。</summary>
    public const string TaskRerun = "Task.Rerun";

    /// <summary>回答内容为空，不构成输入。</summary>
    public const string TaskAnswerEmpty = "Task.AnswerEmpty";

    /// <summary>多个节点等待回答，必须指定节点路径。</summary>
    public const string TaskAnswerAmbiguous = "Task.AnswerAmbiguous";

    /// <summary>任务未暂停。</summary>
    public const string TaskNotPaused = "Task.NotPaused";

    /// <summary>任务已暂停。</summary>
    public const string TaskAlreadyPaused = "Task.AlreadyPaused";

    /// <summary>任务已完成，不能暂停。</summary>
    public const string TaskDoneCannotPause = "Task.DoneCannotPause";

    /// <summary>任务已完成，不能终止。</summary>
    public const string TaskDoneCannotTerminate = "Task.DoneCannotTerminate";

    /// <summary>任务已终止。</summary>
    public const string TaskTerminated = "Task.Terminated";

    /// <summary>任务还有执行在跑，不能丢弃。</summary>
    public const string TaskLiveCannotDrop = "Task.LiveCannotDrop";

    /// <summary>任务没有收口，不能丢弃。</summary>
    public const string TaskNotSettled = "Task.NotSettled";

    /// <summary>任务不可恢复。</summary>
    public const string TaskNotResumable = "Task.NotResumable";

    /// <summary>存档版本不受支持。</summary>
    public const string RecordVersion = "Record.Version";

    /// <summary>存档格式不合法。</summary>
    public const string RecordFormat = "Record.Format";

    /// <summary>流程快照无法编译。</summary>
    public const string RecordFlowSnapshot = "Record.FlowSnapshot";

    /// <summary>存档读取失败。</summary>
    public const string RecordRead = "Record.Read";

    /// <summary>任务租约被其他进程持有。</summary>
    public const string TaskLease = "Task.Lease";

    /// <summary>存档写入失败。</summary>
    public const string RecordWrite = "Record.Write";
}