using Kuroe.Application.Model;
using ErrorOr;

namespace Kuroe.Application.Contract;

/// <summary>工作目录的路径布局。</summary>
public sealed record KuroeWorkspaceLayout(
    string WorkingDirectory,
    string ConfigDirectory,
    string TasksDirectory,
    string RecordsDirectory,
    string AssistantDirectory,
    string AssistantRecordsDirectory,
    string UserSettingsFile,
    string CatalogFile,
    string HostStartInputsFile);

/// <summary>解析工作目录路径布局。</summary>
public static class KuroeWorkspaces
{
    /// <summary>工作目录的布局规则，与核心存储位置一致。</summary>
    public static KuroeWorkspaceLayout At(string directory)
    {
        string root = Path.GetFullPath(directory);
        string kuroe = Path.Combine(root, ".kuroe");
        string config = Path.Combine(kuroe, "config");
        string tasks = Path.Combine(kuroe, "tasks");
        string assistant = Path.Combine(kuroe, "assistant");

        return new KuroeWorkspaceLayout(
            root,
            config,
            tasks,
            Path.Combine(tasks, ".records"),
            assistant,
            Path.Combine(assistant, "records"),
            Path.Combine(config, "settings.json"),
            Path.Combine(config, "catalog.json"),
            Path.Combine(config, "hostStartInputs.json"));
    }

    /// <summary>解析启动参数给出的工作目录：空白用当前目录，非法路径返回错误。</summary>
    public static ErrorOr<KuroeWorkspaceLayout> Resolve(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return At(Directory.GetCurrentDirectory());
        }

        try
        {
            return At(Path.GetFullPath(directory));
        }
        catch (ArgumentException)
        {
            return Error.Validation(FlowErrorCodes.WorkDirectoryInvalid, $"工作目录不是合法路径：{directory}");
        }
    }
}

/// <summary>一次统一的代码接口会话：各能力端口、启动摘要、恢复报告与后台事件。</summary>
public interface IKuroeSession : IAsyncDisposable
{
    /// <summary>等待型节点的交付端口。</summary>
    IPendingDelivery Delivery { get; }

    /// <summary>任务动作端口。</summary>
    ITaskActionPort Actions { get; }

    /// <summary>流程模板目录的只读入口。</summary>
    IFlowTemplates Flows { get; }

    /// <summary>流程库的维护入口。</summary>
    IFlowLibraryPort Library { get; }

    /// <summary>内置助手会话的端口。</summary>
    IAssistantSessions Assistant { get; }

    /// <summary>模型与提供商目录的端口。</summary>
    ICatalogPort Catalog { get; }

    /// <summary>生效配置的端口。</summary>
    ISettingsPort Settings { get; }

    /// <summary>工具条目目录。</summary>
    IToolCatalog Tools { get; }

    /// <summary>任务快照的只读查询面。</summary>
    ITaskReader Tasks { get; }

    /// <summary>启动摘要。</summary>
    StartupSummary Summary { get; }

    /// <summary>当前时刻，取会话装配时注入的时钟。</summary>
    DateTimeOffset Now { get; }

    /// <summary>执行侧通知的到达事件。可能在后台线程触发。</summary>
    event Action<ExecutionNotice>? Notified;

    /// <summary>内置助手一轮后台对话结束的到达事件。可能在后台线程触发。</summary>
    event Action<DialogueTurnArrival>? TurnCompleted;

    /// <summary>任务状态变化的到达事件。可能在后台线程与任务锁内触发。</summary>
    event Action<TaskId>? TaskChanged;

    /// <summary>会话流式更新的到达事件。可能在后台线程触发。</summary>
    event Action<DialogueStreamUpdate>? StreamChanged;

    /// <summary>加载任务与对话存档并合并恢复报告；只加载一次，再次调用返回空报告。</summary>
    TaskLoadReport Restore();
}

/// <summary>一次会话装配的结果。</summary>
public abstract record KuroeSessionStartup
{
    /// <summary>装配完成。</summary>
    public sealed record Started(IReadOnlyList<Error> Warnings, IKuroeSession Session) : KuroeSessionStartup;

    /// <summary>装配失败，后续步骤不再执行。</summary>
    public sealed record Rejected(IReadOnlyList<Error> Warnings, IReadOnlyList<Error> Errors) : KuroeSessionStartup;
}
