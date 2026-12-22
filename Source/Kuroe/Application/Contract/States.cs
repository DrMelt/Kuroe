namespace Kuroe.Application.Contract;

/// <summary>任务的整体状态。</summary>
public enum TaskState
{
    /// <summary>有执行在跑或排队。</summary>
    Running,

    /// <summary>有执行节点被阻塞。</summary>
    Blocked,

    /// <summary>已暂停，可恢复。</summary>
    Paused,

    /// <summary>全部执行节点走完流程。</summary>
    Done,

    /// <summary>已终止，不再推进。</summary>
    Terminated,
}

/// <summary>任务状态的终态判定。</summary>
public static class TaskStates
{
    /// <summary>已走完或已终止，两者都不再自动推进。</summary>
    public static bool IsSettled(this TaskState state) => state is TaskState.Done or TaskState.Terminated;
}

/// <summary>一次执行的状态。</summary>
public enum ExecutionState
{
    /// <summary>入队后等待并发额度。</summary>
    Queued,

    /// <summary>正在执行。</summary>
    Running,

    /// <summary>正常结束。</summary>
    Succeeded,

    /// <summary>失败或未收口。</summary>
    Failed,

    /// <summary>被中断。</summary>
    Interrupted,
}

/// <summary>执行状态的终态判定。</summary>
public static class ExecutionStates
{
    /// <summary>不再变化。</summary>
    public static bool IsSettled(this ExecutionState state) =>
        state is ExecutionState.Succeeded or ExecutionState.Failed or ExecutionState.Interrupted;

    /// <summary>还在排队或正在执行。</summary>
    public static bool IsLive(this ExecutionState state) => !state.IsSettled();
}

/// <summary>步骤或分组在某一刻的状态。</summary>
public enum FlowItemState
{
    /// <summary>尚未开始。</summary>
    Pending,

    /// <summary>推进中。</summary>
    Running,

    /// <summary>停在阻塞。</summary>
    Blocked,

    /// <summary>已完成。</summary>
    Done,

    /// <summary>随任务取消。</summary>
    Canceled,
}

/// <summary>开始端口的输入来源。</summary>
public enum FlowStartKind
{
    /// <summary>由用户提交输入。</summary>
    Content,

    /// <summary>流程定义固定值。</summary>
    Fixed,

    /// <summary>由宿主开始输入表提供。</summary>
    Host,

    /// <summary>不承载内容，自动放行。</summary>
    Automatic,
}

/// <summary>任务快照里等待外部输入的步骤种类。</summary>
public enum PendingStepKind
{
    /// <summary>等待外部输入。</summary>
    Input,

    /// <summary>等待批准。</summary>
    Approve,
}

/// <summary>过程记录的严重程度。</summary>
public enum ProcessRecordLevel
{
    /// <summary>一般过程信息。</summary>
    Information,

    /// <summary>可恢复的问题或需要留意的结果。</summary>
    Warning,

    /// <summary>失败或阻塞原因。</summary>
    Error,
}

/// <summary>通知的严重程度。</summary>
public enum NoticeLevel
{
    /// <summary>不需要处理的推进事件。</summary>
    Information,

    /// <summary>可恢复的问题。</summary>
    Warning,

    /// <summary>失败。</summary>
    Error,
}

/// <summary>执行端口承载的内容种类。</summary>
public enum ExecutionPortKind
{
    /// <summary>文本。</summary>
    Text,

    /// <summary>上下文。</summary>
    Context,

    /// <summary>触发信号。</summary>
    Signal,
}

/// <summary>执行输出端口的产出方。</summary>
public enum ExecutionOutputOrigin
{
    /// <summary>由执行契约交回。</summary>
    Contract,

    /// <summary>由执行器直接产出。</summary>
    Executor,
}

/// <summary>一次执行的产出形态。</summary>
public enum ExecutionOutputKind
{
    /// <summary>经执行端口交回。</summary>
    Ports,

    /// <summary>一段文本。</summary>
    Content,
}

/// <summary>执行器报告给出的执行阶段。</summary>
public enum ExecutionReportPhase
{
    /// <summary>已建立，尚未开始工作。</summary>
    Started,

    /// <summary>正常完成。</summary>
    Succeeded,

    /// <summary>失败。</summary>
    Failed,

    /// <summary>被中断。</summary>
    Interrupted,
}
