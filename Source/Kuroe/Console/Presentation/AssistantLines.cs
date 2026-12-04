using ErrorOr;
using Kuroe.Console.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>助手页的文案与行：字段标签、状态说明、区块标题与省略提示都只在这里出现。
/// 忙碌的措辞取共享表现层的运行状态文案，空闲而任务在跑时说明在等输入，其余取共享状态文案；
/// 忙碌拒绝发送的一行也取自这里，路由不留字面量副本。只给行与对话工作区，渲染由界面决定。</summary>
internal static class AssistantLines
{
    /// <summary>用户消息的区块标题。</summary>
    public const string User = "用户";

    /// <summary>助手消息与尾部执行状态的区块标题。</summary>
    public const string Assistant = "Kuroe 助手";

    /// <summary>会话空闲且任务状态为运行时的状态说明：任务在等下一轮输入。</summary>
    public const string WaitingInput = "等待输入";

    /// <summary>会话忙碌时的状态说明，取共享表现层里运行状态的同一文案。</summary>
    public static readonly string Busy = Labels.Of(TaskState.Running);

    /// <summary>会话忙碌时拒绝发送的一行警告，路由与页面都取这一处文案。</summary>
    public const string BusyRefused = "会话正在执行，等本轮结束后再发送。";

    /// <summary>历史读取失败时的一行前缀。</summary>
    public const string HistoryFailed = "历史读取失败：";

    /// <summary>更早的消息未显示时的省略提示。</summary>
    public const string MessagesOmitted = "更早的消息未显示。";

    /// <summary>更早的未完成轮次未显示时的省略提示。</summary>
    public const string TailOmitted = "更早的未完成轮次未显示。";

    /// <summary>还没有任何对话时的一行提示。</summary>
    public const string EmptyHistory = "还没有对话。";

    /// <summary>没有当前会话时的一行提示。</summary>
    public const string NoSession = "还没有会话，选择「新建会话」开始对话。";

    /// <summary>左侧会话栏的新建会话项。</summary>
    public const string NewSessionEntry = "＋ 新建会话";

    /// <summary>左侧会话栏里当前会话的标记。</summary>
    public const string CurrentMark = "●";

    /// <summary>左侧会话栏里其它会话的标记。</summary>
    public const string OtherMark = "○";

    /// <summary>输入栏可用时的按键提示。</summary>
    public const string ComposerHint = "Enter 发送 · Shift+Enter 换行";

    /// <summary>输入栏在会话忙碌时的禁用提示。</summary>
    public const string ComposerBusy = "本轮执行中，等结束后再发送。";

    /// <summary>输入栏在没有会话时的禁用提示。</summary>
    public const string ComposerNoSession = "先新建会话，再输入消息。";

    /// <summary>发送按钮的文案。</summary>
    public const string SendButton = "发送";

    /// <summary>历史里最多显示的消息条数。</summary>
    public const int MessageLimit = 40;

    /// <summary>尾部最多显示的执行条数。</summary>
    public const int TailLimit = 20;

    /// <summary>会话的状态说明：忙碌时取运行状态的共享文案，空闲且任务状态为运行时说明在等输入，
    /// 其余取共享表现层的任务状态文案。</summary>
    /// <param name="session">会话视图。</param>
    public static string Status(SessionView session)
    {
        if (session.Busy)
        {
            return Busy;
        }

        return session.State == TaskState.Running ? WaitingInput : Labels.Of(session.State);
    }

    /// <summary>会话状态的色调：一律由共享色调表按状态给出，忙碌取运行状态的那一档。</summary>
    /// <param name="session">会话视图。</param>
    public static Tone StatusTone(SessionView session) =>
        ToneTable.Of(session.Busy ? TaskState.Running : session.State);

    /// <summary>没有当前会话时的一页。</summary>
    public static IReadOnlyList<ContentLine> None() => [new ContentLine(NoSession, Tone.Hint)];

    /// <summary>会话页的正文行：标题、模型、回复语言、模式与状态，随后是历史与尾部执行。</summary>
    /// <param name="session">会话视图。</param>
    /// <param name="history">会话历史，读取失败时其错误先行写出且尾部照常显示。</param>
    public static IReadOnlyList<ContentLine> Of(SessionView session, DialogueHistoryView history)
    {
        List<ContentLine> lines = Head(session);
        foreach (ChatMessage message in Body(history, truncate: true))
        {
            AddLines(lines, message);
        }

        return lines;
    }

    /// <summary>历史整体读取失败时的一页：头部字段与逐条错误，尾部无处可取。</summary>
    /// <param name="session">会话视图。</param>
    /// <param name="errors">读取失败的错误。</param>
    public static IReadOnlyList<ContentLine> Failed(SessionView session, IReadOnlyList<Error> errors)
    {
        List<ContentLine> lines = Head(session);

        foreach (Error error in errors)
        {
            lines.Add(new ContentLine($"{HistoryFailed}{error.Description}", Tone.Error));
        }

        return lines;
    }

    /// <summary>助手页的对话工作区：当前会话信息、左侧会话项、消息流与输入栏。</summary>
    /// <param name="session">当前会话，没有时为空。</param>
    /// <param name="history">当前会话历史，没有当前会话时为空。</param>
    /// <param name="sessions">全部会话，按端口给出的顺序。</param>
    public static PageChat Chat(
        SessionView? session,
        DialogueHistoryView? history,
        IReadOnlyList<SessionView> sessions)
    {
        IReadOnlyList<ContentLine> header = session is null
            ? [new ContentLine(NoSession, Tone.Hint)]
            :
            [
                new ContentLine($"模型：{session.Model} · 回复语言：{session.Language}", Tone.Hint),
                new ContentLine($"模式：{session.ModeLabel} · 状态：{Status(session)}", StatusTone(session)),
            ];
        IReadOnlyList<ChatMessage> messages = session is null || history is null
            ? []
            : Body(history, truncate: false);
        bool enabled = session is null || !session.Busy;
        ChatComposer composer = new(
            CommandLabels.Send,
            ComposerHint,
            enabled,
            session is null ? ComposerNoSession : ComposerBusy,
            PageCommand.SendMessage);

        return new PageChat(
            session?.Id.Value ?? string.Empty,
            session?.Title ?? PageNames.Assistant,
            header,
            Entries(sessions, session?.Id),
            messages,
            composer);
    }

    /// <summary>会话页前五行：会话标题、模型、回复语言、模式与状态。</summary>
    private static List<ContentLine> Head(SessionView session) =>
    [
        Field("会话", session.Title, Tone.Normal),
        Field("模型", session.Model, Tone.Normal),
        Field("回复语言", session.Language, Tone.Normal),
        Field("模式", session.ModeLabel, Tone.Normal),
        Field("状态", Status(session), StatusTone(session)),
    ];

    /// <summary>左侧会话栏：首项为新建会话，其后每个会话一行，当前会话带标记。</summary>
    private static IReadOnlyList<ChatEntry> Entries(IReadOnlyList<SessionView> sessions, TaskId? active)
    {
        List<ChatEntry> entries =
        [
            new ChatEntry(
                NewSessionEntry,
                Tone.Menu,
                false,
                PageRowAction.Run(PageCommand.NewSession)),
        ];

        foreach (SessionView session in sessions)
        {
            bool current = active is { } id && session.Id == id;
            entries.Add(new ChatEntry(
                $"{(current ? CurrentMark : OtherMark)} {Truncation.Marked(session.Title, Truncation.TitleLimit)}",
                StatusTone(session),
                current,
                PageRowAction.Run(new PageCommand(PageCommandKind.SelectSession, session.Id.Value))));
        }

        return entries;
    }

    /// <summary>历史消息与尾部执行：读取错误、省略提示、双方文本与执行状态按顺序给出。</summary>
    private static IReadOnlyList<ChatMessage> Body(DialogueHistoryView history, bool truncate)
    {
        List<ChatMessage> messages = [];

        foreach (Error error in history.Errors)
        {
            messages.Add(new ChatMessage(string.Empty, Tone.Hint, $"{HistoryFailed}{error.Description}", Tone.Error, false));
        }

        AddMessages(
            messages,
            history.Messages,
            history.Errors.Count == 0 && history.Tail.Count == 0,
            truncate);
        AddTail(messages, history.Tail, truncate);

        return messages;
    }

    /// <summary>用户与助手两方的消息：按消息分区块，是否截取由调用方决定，条数过多时只显示最近一段。</summary>
    private static void AddMessages(
        List<ChatMessage> messages,
        IReadOnlyList<DialogueMessageView> source,
        bool showEmptyHint,
        bool truncate)
    {
        IReadOnlyList<DialogueMessageView> shown = source;
        if (shown.Count > MessageLimit)
        {
            shown = [.. shown.Skip(shown.Count - MessageLimit)];
            messages.Add(new ChatMessage(string.Empty, Tone.Hint, MessagesOmitted, Tone.Hint, false));
        }

        if (shown.Count == 0)
        {
            if (showEmptyHint)
            {
                messages.Add(new ChatMessage(string.Empty, Tone.Hint, EmptyHistory, Tone.Hint, false));
            }

            return;
        }

        foreach (DialogueMessageView message in shown)
        {
            messages.Add(new ChatMessage(
                message.FromUser ? User : Assistant,
                message.FromUser ? Tone.Input : Tone.Section,
                truncate ? Truncation.Marked(message.Text, Truncation.MessageLimit) : message.Text,
                Tone.Normal,
                message.FromUser));
        }
    }

    /// <summary>尾部执行：用户输入与执行状态，失败原因附在状态之后，是否截取由调用方决定，条数过多时只显示最近一段。</summary>
    private static void AddTail(
        List<ChatMessage> messages,
        IReadOnlyList<DialogueTailView> tail,
        bool truncate)
    {
        IReadOnlyList<DialogueTailView> shown = tail;
        if (shown.Count > TailLimit)
        {
            shown = [.. shown.Skip(shown.Count - TailLimit)];
            messages.Add(new ChatMessage(string.Empty, Tone.Hint, TailOmitted, Tone.Hint, false));
        }

        foreach (DialogueTailView execution in shown)
        {
            if (execution.Input.Length > 0)
            {
                messages.Add(new ChatMessage(
                    User,
                    Tone.Input,
                    truncate ? Truncation.Marked(execution.Input, Truncation.MessageLimit) : execution.Input,
                    Tone.Normal,
                    true));
            }

            string state = $"〔{Labels.Of(execution.State)}〕";
            string text = execution.Failures.Count == 0
                ? state
                : $"{state}{string.Join('；', execution.Failures)}";
            messages.Add(new ChatMessage(Assistant, Tone.Section, text, ToneTable.Of(execution.State), false));
        }
    }

    /// <summary>把一条消息展成正文行：有角色标题时标题先行。</summary>
    private static void AddLines(List<ContentLine> lines, ChatMessage message)
    {
        if (message.Speaker.Length > 0)
        {
            lines.Add(new ContentLine(message.Speaker, Tone.Section));
        }

        lines.Add(new ContentLine(message.Text, message.TextTone));
    }

    /// <summary>一行字段：标签与取值。</summary>
    private static ContentLine Field(string label, string value, Tone tone) =>
        new($"{label}：{value}", tone);
}

/// <summary>会话列表的行：一行一个会话，给出标识、标题、模型、模式、状态与最近活动。</summary>
internal static class SessionListLines
{
    /// <summary>还没有会话时的一行提示。</summary>
    public const string Empty = "还没有会话，选择「新建会话」开始对话。";

    /// <summary>会话列表的正文行，按端口给出的顺序。</summary>
    /// <param name="sessions">全部会话。</param>
    public static IReadOnlyList<ContentLine> Of(IReadOnlyList<SessionView> sessions)
    {
        if (sessions.Count == 0)
        {
            return [new ContentLine(Empty, Tone.Hint)];
        }

        return [.. sessions.Select(Line)];
    }

    /// <summary>选择会话时的一项：标识与标题、模型与状态。</summary>
    /// <param name="session">会话视图。</param>
    public static string PickItem(SessionView session) =>
        $"#{session.Id.Short} {Truncation.Marked(session.Title, Truncation.TitleLimit)}"
        + $" · {session.Model} · {AssistantLines.Status(session)}";

    /// <summary>一个会话的一行。</summary>
    private static ContentLine Line(SessionView session) =>
        new(
            $"#{session.Id.Short} · {Truncation.Marked(session.Title, Truncation.TitleLimit)}"
            + $" · {session.Model} · {session.ModeLabel} · {AssistantLines.Status(session)}"
            + $" · 最近 {Labels.Clock(session.LastActivityAt)}",
            AssistantLines.StatusTone(session));
}

/// <summary>助手会话动作的结果文案与后台轮次的通知文案，文案只在这里出现。</summary>
internal static class AssistantResults
{
    /// <summary>新建会话成功。</summary>
    /// <param name="session">新建的会话。</param>
    public static string Created(SessionView session) => $"已新建会话 {session.Title}。";

    /// <summary>切换模式成功，下一轮生效。</summary>
    /// <param name="mode">模式显示名。</param>
    public static string ModeSwitched(string mode) => $"模式已切换为{mode}，下一轮生效。";

    /// <summary>选择会话成功。</summary>
    /// <param name="session">选中的会话。</param>
    public static string Selected(SessionView session) => $"已选择会话 {session.Title}。";

    /// <summary>重命名会话成功。</summary>
    public const string Renamed = "会话已重命名。";

    /// <summary>删除会话成功。</summary>
    public const string Deleted = "会话已删除。";

    /// <summary>已把一条消息交给后台轮次。</summary>
    /// <param name="session">会话标识。</param>
    public static string Sent(TaskId session) => $"已把消息交给 {session.Short} 的后台轮次。";

    /// <summary>后台轮次完成的一行提示。</summary>
    /// <param name="session">会话标识。</param>
    public static string TurnCompleted(TaskId session) => $"会话 #{session.Short} 已完成。";

    /// <summary>后台轮次失败的一行提示。</summary>
    /// <param name="session">会话标识。</param>
    /// <param name="errors">失败原因。</param>
    public static string TurnFailed(TaskId session, IReadOnlyList<Error> errors) =>
        $"会话 #{session.Short} 失败：{string.Join('；', errors.Select(error => error.Description))}";

    /// <summary>后台轮次结束的一行通知：成功与失败各取一句，色调随之给出。</summary>
    /// <param name="arrival">到达事件的会话与失败原因。</param>
    public static (string Text, Tone Tone) TurnNotice(DialogueTurnArrival arrival) =>
        arrival.Succeeded
            ? (TurnCompleted(arrival.Session), Tone.Success)
            : (TurnFailed(arrival.Session, arrival.Errors), Tone.Error);
}