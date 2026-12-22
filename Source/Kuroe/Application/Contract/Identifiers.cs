using System.Globalization;

namespace Kuroe.Application.Contract;

/// <summary>错误码的文字常量，供跨层判断。</summary>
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
    /// <summary>流程条目不合法。</summary>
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

    /// <summary>模型选择不按设置路径写入，只经模型选择维护。</summary>
    public const string SettingsModelPath = "Settings.ModelPath";
    /// <summary>写入的值是 JSON null。</summary>
    public const string SettingsNullValue = "Settings.NullValue";
    /// <summary>工具配置无法读取。</summary>
    public const string ToolRead = "Tool.Read";
    /// <summary>工具配置内容不是合法 JSON 或结构不符。</summary>
    public const string ToolFormat = "Tool.Format";
    /// <summary>命令工具定义本身不合规。</summary>
    public const string ToolInvalid = "Tool.Invalid";
    /// <summary>配置的工具与其他已注册工具重名。</summary>
    public const string ToolDuplicate = "Tool.Duplicate";
    /// <summary>多条工具路径的模型调用名相同。</summary>
    public const string ToolCallName = "Tool.CallName";
    /// <summary>工具面附加路径不在已注册的工具定义中。</summary>
    public const string ToolFace = "Tool.Face";
    /// <summary>启动参数给出的工作目录不是合法路径。</summary>
    public const string WorkDirectoryInvalid = "WorkDirectory.Invalid";
    /// <summary>命令行执行中出现未预期异常。</summary>
    public const string CliInternal = "Cli.Internal";
    /// <summary>命令行操作缺少提供商凭据。</summary>
    public const string CliCredentialMissing = "Cli.CredentialMissing";
    /// <summary>任务工作目录已被同名目录或文件占用。</summary>
    public const string TaskWorkspaceConflict = "TaskWorkspace.Conflict";
    /// <summary>任务工作目录无法建立。</summary>
    public const string TaskWorkspaceCreate = "TaskWorkspace.Create";
    /// <summary>宿主开始输入表的读取、名字校验与流程开始入口不一致。</summary>
    public const string TaskStartInput = "Task.StartInput";
    /// <summary>对话轮次无法继续。</summary>
    public const string DialogueBusy = "Dialogue.Busy";
    /// <summary>请求内容不合法。</summary>
    public const string RequestInvalid = "Request.Invalid";
    /// <summary>内部错误。</summary>
    public const string Internal = "Application.Internal";
}

/// <summary>任务标识：跨进程唯一的 32 位十六进制键。界面显示末尾 8 位，存储与引用使用完整键。</summary>
public readonly record struct TaskId(string Value)
{
    private const int KeyLength = 32;
    private const int DisplayKeyLength = 8;

    /// <summary>以固定值构造键，供测试与稳定数据使用。运行期分配用 <see cref="New"/>。</summary>
    public TaskId(int value) : this(value.ToString("x32", CultureInfo.InvariantCulture))
    {
    }

    /// <summary>生成新键。</summary>
    public static TaskId New() => new(Guid.CreateVersion7().ToString("N"));

    /// <summary>解析完整键，格式不符时返回 false。</summary>
    public static bool TryParse(string? text, out TaskId id)
    {
        if (text is { Length: KeyLength } && Guid.TryParseExact(text, "N", out _))
        {
            id = new TaskId(text);

            return true;
        }

        id = default;

        return false;
    }

    /// <summary>界面与错误消息使用的展示键。</summary>
    public string DisplayKey => Value is { Length: > DisplayKeyLength } text ? text[^DisplayKeyLength..] : Value;

    /// <summary>按完整键的末尾段匹配短键引用。</summary>
    public bool MatchesShort(string reference) =>
        reference.Length > 0 && Value is { } key && key.EndsWith(reference, StringComparison.OrdinalIgnoreCase);

    /// <summary>任务标识的文本形式。</summary>
    public override string ToString() => $"任务 {DisplayKey}";
}

/// <summary>执行标识，跨任务全局递增。</summary>
public readonly record struct ExecutionId(int Value)
{
    /// <summary>执行标识的文本形式。</summary>
    public override string ToString() => $"执行 #{Value}";
}

/// <summary>端口名，展示即原文。</summary>
public readonly record struct PortName(string Value)
{
    /// <summary>端口名的文本形式。</summary>
    public override string ToString() => Value;
}

/// <summary>执行步骤标识。</summary>
public readonly record struct ExecutionStepId(string Value)
{
    /// <summary>步骤标识的文本形式。</summary>
    public override string ToString() => Value;
}

/// <summary>执行归属标识。</summary>
public readonly record struct ExecutionOwnerId(string Value)
{
    /// <summary>归属标识的文本形式。</summary>
    public override string ToString() => Value;
}

/// <summary>执行器身份。</summary>
public readonly record struct ExecutorIdentity(string Value)
{
    /// <summary>执行器身份的文本形式。</summary>
    public override string ToString() => Value;
}

/// <summary>流程实现标识。</summary>
public readonly record struct FlowImplementation(string Value)
{
    /// <summary>实现标识的文本形式。</summary>
    public override string ToString() => Value;
}
