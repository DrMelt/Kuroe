using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>对话页面的构建器：会话页给出会话信息、历史与尾部执行，交给对话工作区承载；
/// 会话列表页一条一个会话。命令与下级页由这一层给出。</summary>
/// <param name="dialogue">内置助手会话的端口。</param>
public sealed class DialoguePage(IClientDialogue dialogue)
{
    /// <summary>会话页本身不是下级页，进入助手入口即是会话页；下级页只给会话列表。</summary>
    public static IReadOnlyList<PageDescriptor> Children() =>
        [new PageDescriptor(PageNames.SessionList, [])];

    /// <summary>取助手层级的一页文档。</summary>
    /// <param name="path">页面在层级中的位置。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(PagePath path, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count == 2)
        {
            return await SessionAsync(cancellationToken).ConfigureAwait(false);
        }

        return keys[2] == PageNames.SessionList
            ? await SessionListAsync(cancellationToken).ConfigureAwait(false)
            : PageFallbacks.Missing();
    }

    private async Task<PageDocument> SessionAsync(CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<SessionView>> all = await dialogue.AllAsync(cancellationToken).ConfigureAwait(false);
        if (all.IsError)
        {
            return PageFallbacks.Failure(all.ErrorsOrEmptyList);
        }

        IReadOnlyList<SessionView> sessions = all.Value;
        ErrorOr<SessionView?> active = await dialogue.ActiveAsync(cancellationToken).ConfigureAwait(false);
        if (active.IsError)
        {
            return PageFallbacks.Failure(active.ErrorsOrEmptyList);
        }

        if (active.Value is not { } session)
        {
            return new PageDocument(new PageContent.ChatPage(AssistantLines.Chat(null, null, sessions)))
            {
                Commands = [PageCommand.NewSession],
                Children = Children(),
                Name = PageNames.Assistant,
            };
        }

        ErrorOr<DialogueHistoryView> history = await dialogue.HistoryAsync(session.Id, cancellationToken)
            .ConfigureAwait(false);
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
                new PageCommand(PageCommandKind.SendMessage, session.Id.Value),
                PageCommand.SwitchModel,
                new PageCommand(PageCommandKind.SwitchMode, session.Id.Value),
                new PageCommand(PageCommandKind.ChangeTools, session.Id.Value),
                new PageCommand(PageCommandKind.RenameSession, session.Id.Value),
                new PageCommand(PageCommandKind.DeleteSession, session.Id.Value),
            ],
            Children = Children(),
            Name = session.Title,
        };

    /// <summary>会话列表页：一条一个会话，条目携带选择会话的动作；没有会话时只给一行提示。</summary>
    private async Task<PageDocument> SessionListAsync(CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<SessionView>> all = await dialogue.AllAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SessionView> sessions = all.IsError ? [] : all.Value;
        List<PageSegment> segments = all.IsError
            ? [new PageSegment.Text([.. all.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))])]
            : sessions.Count == 0
                ? [new PageSegment.Text([PageLine.Hint(SessionListLines.Empty)])]
                : [new PageSegment.Entries(SessionListLines.Entries(sessions))];

        return new PageDocument(new PageContent.BlockPage(segments))
        {
            Commands = [PageCommand.NewSession, PageCommand.SelectSession],
            Name = PageNames.SessionList,
        };
    }
}
