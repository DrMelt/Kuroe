using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;

namespace Kuroe.ConsoleTui;

/// <summary>一次全屏终端的会话。恢复报告与收口动作由它交出，界面只经接口使用。</summary>
internal interface ITuiSession : IAsyncDisposable
{
    /// <summary>取任务与对话两份恢复报告并合并。恢复失败是否阻断不在这一层判定。</summary>
    TaskLoadReport Restore();
}