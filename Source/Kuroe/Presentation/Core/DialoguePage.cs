using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>对话页面的构建器：会话页给出会话信息、历史与尾部执行，交给对话工作区承载；
/// 会话列表页一条一个会话。命令与下级页由这一层给出。</summary>
/// <param name="assistant">内置助手会话的端口。</param>
public sealed class DialoguePage(IAssistantSessions assistant)
{
    /// <summary>会话页本身不是下级页，进入助手入口即是会话页；下级页只给会话列表。</summary>
    public static IReadOnlyList<PageDescriptor> Children() =>
        [new PageDescriptor(PageNames.SessionList, [])];

    /// <summary>按页面路径取助手层级的一页文档。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    public PageDocument Read(PagePath path)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count == 2)
        {
            return Session();
        }

        return keys[2] == PageNames.SessionList
            ? SessionList()
            : PageFallbacks.Missing();
    }

    /// <summary>异步取助手层级的一页文档，会话页经异步端口读取历史。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    public async Task<PageDocument> ReadAsync(PagePath path)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count == 2)
        {
            return await SessionAsync().ConfigureAwait(false);
        }

        return keys[2] == PageNames.SessionList
            ? SessionList()
            : PageFallbacks.Missing();
    }

    /// <summary>会话页：会话标题、模型、回复语言、模式与状态，随后是历史与尾部执行。
    /// 读取失败先给错误提示且尾部照常显示；历史整体取不到时只给头部与错误提示；
    /// 内容完全由对话工作区承载，不再构造按页展开的文本段。</summary>
    private PageDocument Session()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        if (assistant.Active is not { } session)
        {
            return new PageDocument(new PageContent.ChatPage(AssistantLines.Chat(null, null, sessions)))
            {
                Commands = [PageCommand.NewSession],
                Children = Children(),
                Name = PageNames.Assistant,
            };
        }

        ErrorOr<DialogueHistoryView> history = assistant.HistoryAsync(session.Id).GetAwaiter().GetResult();
        DialogueHistoryView read = HistoryOf(history);

        return SessionPage(session, read, sessions);
    }

    private async Task<PageDocument> SessionAsync()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        if (assistant.Active is not { } session)
        {
            return new PageDocument(new PageContent.ChatPage(AssistantLines.Chat(null, null, sessions)))
            {
                Commands = [PageCommand.NewSession],
                Children = Children(),
                Name = PageNames.Assistant,
            };
        }

        ErrorOr<DialogueHistoryView> history = await assistant.HistoryAsync(session.Id).ConfigureAwait(false);
        DialogueHistoryView read = HistoryOf(history);

        return SessionPage(session, read, sessions);
    }

    private static DialogueHistoryView HistoryOf(ErrorOr<DialogueHistoryView> history) =>
        history.IsError
            ? new DialogueHistoryView([], [], history.ErrorsOrEmptyList)
            : history.Value;

    private static PageDocument SessionPage(SessionView session, DialogueHistoryView read, IReadOnlyList<SessionView> sessions) =>
        new(new PageContent.ChatPage(AssistantLines.Chat(session, read, sessions)))
        {
            Commands =
            [
                PageCommand.SendMessage,
                PageCommand.SwitchModel,
                PageCommand.SwitchMode,
                PageCommand.RenameSession,
                PageCommand.DeleteSession,
            ],
            Children = Children(),
            Name = session.Title,
        };

    /// <summary>会话列表页：一条一个会话，条目携带选择会话的动作；没有会话时只给一行提示。
    /// 命令为新建会话与选择会话。</summary>
    private PageDocument SessionList()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        IReadOnlyList<PageSegment> segments = sessions.Count == 0
            ? [new PageSegment.Text([PageLine.Hint(SessionListLines.Empty)])]
            : [new PageSegment.Entries(SessionListLines.Entries(sessions))];

        return new PageDocument(new PageContent.BlockPage(segments))
        {
            Commands = [PageCommand.NewSession, PageCommand.SelectSession],
            Name = PageNames.SessionList,
        };
    }
}
