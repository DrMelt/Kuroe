using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.ConsoleTui;

/// <summary>页面内容的只读来源：按页面路径取任务、助手与流程的只读概况。行与色调在此给出，渲染由界面决定。</summary>
/// <param name="tasks">任务快照的只读查询面。</param>
/// <param name="dialogue">内置助手会话的只读入口。</param>
/// <param name="flows">已注册流程实现的只读入口。</param>
internal sealed class TuiPageContent(ITaskReader tasks, DialogueHost dialogue, IFlowProviderSource flows) : IPageContent
{
    /// <inheritdoc/>
    public IReadOnlyList<ContentLine> Read(PagePath path)
    {
        if (path.Segments.Count < 2)
        {
            return [new ContentLine(PageNames.Missing, Tone.Hint)];
        }

        return path.Segments[1] switch
        {
            PageNames.Tasks => TaskLines(),
            PageNames.Assistant => DialogueLines(),
            PageNames.Flows => FlowLines(),
            _ => [new ContentLine(PageNames.Missing, Tone.Hint)],
        };
    }

    /// <summary>任务列表：任务号、标题、状态与最近活动时刻。</summary>
    private IReadOnlyList<ContentLine> TaskLines()
    {
        IReadOnlyList<TaskSnapshot> snapshots = tasks.Snapshots();
        if (snapshots.Count == 0)
        {
            return [new ContentLine("没有任务。", Tone.Hint)];
        }

        return
        [
            .. snapshots.Select(snapshot => new ContentLine(
                $"{snapshot.Id} · {snapshot.Title} · {Labels.Of(snapshot.State)} · {Labels.Clock(snapshot.LastActivityAt)}",
                ToneTable.Of(snapshot.State))),
        ];
    }

    /// <summary>助手会话列表：标题、模型、状态与轮次。</summary>
    private IReadOnlyList<ContentLine> DialogueLines()
    {
        IReadOnlyList<DialogueSessionInfo> sessions = dialogue.Sessions;
        if (sessions.Count == 0)
        {
            return [new ContentLine("没有会话。", Tone.Hint)];
        }

        return
        [
            .. sessions.Select(session => new ContentLine(
                $"{session.Title} · {session.Model} · {Labels.Of(session.State)} · {session.Rounds} 轮",
                ToneTable.Of(session.State))),
        ];
    }

    /// <summary>流程实现列表：展示名与实现标识。</summary>
    private IReadOnlyList<ContentLine> FlowLines()
    {
        IReadOnlyList<FlowProvider> providers = flows.All();
        if (providers.Count == 0)
        {
            return [new ContentLine("没有流程实现。", Tone.Hint)];
        }

        return
        [
            .. providers.Select(provider => new ContentLine(
                $"{provider.Identity.DisplayName} · {provider.Identity.Implementation}",
                Tone.Normal)),
        ];
    }
}