using ErrorOr;
using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>对话页面的构建器：会话页给出会话信息、历史与尾部执行，交给对话工作区承载；
/// 会话列表页一条一个会话。会话页按注册表取对话形态的页面构造，形态没有构造时落到错误页，
/// 命令与下级页由这一层给出。</summary>
/// <param name="assistant">内置助手会话的端口。</param>
/// <param name="shapes">页面形态注册表。</param>
internal sealed class DialoguePage(IAssistantSessions assistant, PageShapeRegistry shapes)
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

    /// <summary>会话页：会话标题、模型、回复语言、模式与状态，随后是历史与尾部执行。
    /// 读取失败先给错误行且尾部照常显示；历史整体取不到时只给头部与错误行。</summary>
    private PageDocument Session()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        if (assistant.Active is not { } session)
        {
            ErrorOr<PageViewModel> absent = shapes.Of(
                FlowPageShapes.Chat,
                [new PageSegment.Text(AssistantLines.None())],
                AssistantLines.Chat(null, null, sessions));
            if (absent.IsError)
            {
                return PageFallbacks.Failure(absent.ErrorsOrEmptyList);
            }

            return new PageDocument(absent.Value)
            {
                Commands = [PageCommand.NewSession],
                Children = Children(),
                Name = PageNames.Assistant,
            };
        }

        ErrorOr<DialogueHistoryView> history = assistant.History(session.Id);
        DialogueHistoryView read = history.IsError
            ? new DialogueHistoryView([], [], history.ErrorsOrEmptyList)
            : history.Value;
        IReadOnlyList<PageLine> lines = history.IsError
            ? AssistantLines.Failed(session, history.ErrorsOrEmptyList)
            : AssistantLines.Of(session, read);

        ErrorOr<PageViewModel> view = shapes.Of(
            FlowPageShapes.Chat,
            [new PageSegment.Text(lines)],
            AssistantLines.Chat(session, read, sessions));
        if (view.IsError)
        {
            return PageFallbacks.Failure(view.ErrorsOrEmptyList);
        }

        return new PageDocument(view.Value)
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
    }

    /// <summary>会话列表页：一条一个会话，条目携带选择会话的动作；没有会话时只给一行提示。
    /// 页面按块形态取构造，命令为新建会话与选择会话。</summary>
    private PageDocument SessionList()
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        IReadOnlyList<PageSegment> segments = sessions.Count == 0
            ? [new PageSegment.Text([PageLine.Hint(SessionListLines.Empty)])]
            : [new PageSegment.Entries(SessionListLines.Entries(sessions))];
        ErrorOr<PageViewModel> view = shapes.Of(FlowPageShapes.Block, segments);

        return view.IsError
            ? PageFallbacks.Failure(view.ErrorsOrEmptyList)
            : new PageDocument(view.Value)
            {
                Commands = [PageCommand.NewSession, PageCommand.SelectSession],
                Name = PageNames.SessionList,
            };
    }
}