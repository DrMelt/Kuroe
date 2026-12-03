using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Execution.Shared.Notice;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;

namespace Kuroe.ConsoleTui;

/// <summary>一次全屏终端的会话。恢复报告、页面内容来源、交付端口与后台通知由它交出，界面只经接口使用。</summary>
internal interface ITuiSession : IAsyncDisposable
{
    /// <summary>页面内容来源，按页面给出一页。</summary>
    IPageContent Content { get; }

    /// <summary>等待型节点的交付端口。</summary>
    IPendingDelivery Delivery { get; }

    /// <summary>执行侧通知的到达事件。可能在后台线程触发，处理方只入队。</summary>
    event Action<ExecutionNotice>? Notified;

    /// <summary>取任务与对话两份恢复报告并合并。恢复失败是否阻断不在这一层判定。</summary>
    TaskLoadReport Restore();
}