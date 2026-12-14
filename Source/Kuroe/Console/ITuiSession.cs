using Kuroe.Console.PortContract;
using Kuroe.Kernel.Execution.Contract.Notice;
using Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console;

/// <summary>一次全屏终端的会话。恢复报告、页面内容来源、交付端口、任务动作、流程模板与启动摘要由它交出，
/// 界面只经接口使用。</summary>
internal interface ITuiSession : IAsyncDisposable
{
    /// <summary>页面内容来源，按页面给出一页。</summary>
    IPageContent Content { get; }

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

    /// <summary>启动摘要，供首屏横幅使用。</summary>
    StartupSummary Summary { get; }

    /// <summary>执行侧通知的到达事件。可能在后台线程触发，处理方只入队。</summary>
    event Action<ExecutionNotice>? Notified;

    /// <summary>内置助手一轮后台对话结束的到达事件。可能在后台线程触发，处理方只入队。</summary>
    event Action<DialogueTurnArrival>? TurnCompleted;

    /// <summary>任务状态变化的到达事件。可能在后台线程与任务锁内触发，处理方只投递到界面线程。</summary>
    event Action<TaskId>? TaskChanged;

    /// <summary>任务记录条目变化的到达事件。可能在后台线程触发，处理方只投递到界面线程。</summary>
    event Action<ProcessRecordChange>? RecordChanged;

    /// <summary>取任务与对话两份恢复报告并合并。恢复失败是否阻断不在这一层判定。</summary>
    TaskLoadReport Restore();
}