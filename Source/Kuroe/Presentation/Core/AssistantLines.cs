using ErrorOr;
using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;

namespace Kuroe.Presentation;

/// <summary>助手页的文案与行：字段标签、状态说明、区块标题与省略提示都只在这里出现。
/// 忙碌的措辞取共享表现层的运行状态文案，空闲而任务在跑时说明在等输入，其余取共享状态文案；
/// 忙碌拒绝发送的一行也取自这里，路由不留字面量副本。只给行与对话工作区，渲染由界面决定。
/// 消息只给出完整原文与稳定标识，换行与折叠由界面承担。</summary>
public static class AssistantLines
{
    /// <summary>用户消息的区块标题。</summary>
    public const string User = "用户";

    /// <summary>助手消息与尾部执行状态的区块标题。</summary>
    public const string Assistant = "Kuroe 助手";

    /// <summary>会话空闲且任务状态为运行时的状态说明：任务在等下一轮输入。</summary>
    public const string WaitingInput = "等待输入";

    /// <summary>会话忙碌时的状态说明，取共享表现层里运行状态的同一文案。</summary>
    public static string Busy { get; } = Labels.Of(TaskState.Running);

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

    /// <summary>输入栏可用时的按键提示。</summary>
    public const string ComposerHint = "Enter 发送 · Shift+Enter 换行";

    /// <summary>输入栏在会话忙碌时的禁用提示。</summary>
    public const string ComposerBusy = "本轮执行中，等结束后再发送。";

    /// <summary>输入栏在没有会话时的禁用提示。</summary>
    public const string ComposerNoSession = "先新建会话，再输入消息。";

    /// <summary>发送按钮的文案。</summary>
    public const string SendButton = "发送";

    /// <summary>思考块的头部。</summary>
    public const string Thinking = "思考";

    /// <summary>工具调用块的头部前缀。</summary>
    public const string Tool = "工具";

    /// <summary>没有配对调用的工具结果块的头部。</summary>
    public const string ToolResult = "工具结果";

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

    /// <summary>工具调用块的头部：元信息只给工具路径，实参与结果放在正文。</summary>
    /// <param name="name">工具路径。</param>
    public static string ToolHeader(string name) => $"{Tool} · {name}";

    /// <summary>工具调用块的完整正文：调用与结果各自完整保留，不截断。</summary>
    /// <param name="name">工具路径。</param>
    /// <param name="arguments">实参 JSON，无参时为空对象。</param>
    /// <param name="result">结果文本，没有结果时为空。</param>
    public static string ToolBody(string name, string arguments, string result) =>
        $"{name} {arguments}\n{result}";

    /// <summary>工具调用记录文本的首个名词：取首行第一个词作为工具路径。</summary>
    /// <param name="text">工具调用记录文本。</param>
    public static string ToolName(string text)
    {
        string line = RecordText.Lines(text).FirstOrDefault() ?? string.Empty;
        int space = line.IndexOf(' ');

        return space < 0 ? line : line[..space];
    }

    /// <summary>思考块的流式快照：头部为思考，正文为完整原文，默认折叠。</summary>
    /// <param name="key">块的稳定标识。</param>
    /// <param name="body">思考原文。</param>
    public static ChatPart.Block ReasoningBlock(string key, string body) =>
        new(key, Thinking, Tone.Hint, body, Tone.Normal, Expanded: false);

    /// <summary>工具调用块的流式快照：头部只给工具路径，正文为完整记录原文，默认折叠。</summary>
    /// <param name="key">块的稳定标识。</param>
    /// <param name="text">工具调用记录文本。</param>
    /// <param name="level">记录级别，决定头部与正文的呈现色调。</param>
    public static ChatPart.Block ToolBlock(string key, string text, ProcessRecordLevel level)
    {
        Tone tone = level == ProcessRecordLevel.Information ? Tone.Normal : ToneTable.Of(level);
        Tone bodyTone = level == ProcessRecordLevel.Information ? Tone.Normal : tone;

        return new ChatPart.Block(
            key,
            ToolHeader(ToolName(text)),
            tone,
            text,
            bodyTone,
            Expanded: false);
    }

    /// <summary>历史工具块的色调：结果标记失败时与流式失败记录一致。</summary>
    /// <param name="failed">结果是否标记失败。</param>
    private static Tone ToolTone(bool failed) => failed ? Tone.Warning : Tone.Normal;

    /// <summary>助手页的对话工作区：当前会话信息、左侧会话项、消息流与输入栏。</summary>
    /// <param name="session">当前会话，没有时为空。</param>
    /// <param name="history">当前会话历史，没有当前会话时为空。</param>
    /// <param name="sessions">全部会话，按端口给出的顺序。</param>
    public static PageChat Chat(
        SessionView? session,
        DialogueHistoryView? history,
        IReadOnlyList<SessionView> sessions)
    {
        IReadOnlyList<PageLine> header = session is null
            ? [PageLine.Hint(NoSession)]
            :
            [
                Field("会话", session.Title, Tone.Normal),
                Field("模型", session.Model, Tone.Normal),
                Field("回复语言", session.Language, Tone.Normal),
                Field("模式", session.ModeLabel, Tone.Normal),
                Field("工具", $"{session.ToolCount} 项", Tone.Normal),
                new PageLine($"状态：{Status(session)}", StatusTone(session)),
            ];
        IReadOnlyList<ChatMessage> messages = session is null || history is null
            ? []
            : Body(history);
        bool enabled = session is null || !session.Busy;
        ChatComposer composer = new(
            CommandLabels.Send,
            ComposerHint,
            enabled,
            session is null ? ComposerNoSession : ComposerBusy,
            new PageCommand(PageCommandKind.SendMessage, session?.Id.Value));

        return new PageChat(
            session?.Id.Value ?? string.Empty,
            session?.Title ?? PageNames.Assistant,
            header,
            Sessions(sessions),
            messages,
            composer);
    }

    /// <summary>左侧会话栏：首项为新建会话，其后是独立会话列表页的同一批条目，
    /// 当前会话因而只由本页给出的会话标识判定。</summary>
    private static List<PageEntry> Sessions(IReadOnlyList<SessionView> sessions) =>
    [
        PageEntry.Command(NewSessionEntry, Tone.Menu, PageCommand.NewSession),
        .. sessions.Select(SessionListLines.Entry),
    ];

    /// <summary>历史消息与尾部执行：读取错误、省略提示、双方文本与执行状态按顺序给出。</summary>
    private static List<ChatMessage> Body(DialogueHistoryView history)
    {
        List<ChatMessage> messages = [];

        foreach (Error error in history.Errors)
        {
            messages.Add(Notice($"{HistoryFailed}{error.Description}", Tone.Error));
        }

        AddMessages(messages, history.Messages, history.Errors.Count == 0 && history.Tail.Count == 0);
        AddTail(messages, history.Tail);

        return messages;
    }

    /// <summary>用户与助手两方的消息：按消息分区块，条数过多时只显示最近一段。</summary>
    private static void AddMessages(
        List<ChatMessage> messages,
        IReadOnlyList<DialogueMessageView> source,
        bool showEmptyHint)
    {
        IReadOnlyList<DialogueMessageView> shown = source;
        if (shown.Count > MessageLimit)
        {
            shown = [.. shown.Skip(shown.Count - MessageLimit)];
            messages.Add(Notice(MessagesOmitted, Tone.Hint));
        }

        if (shown.Count == 0)
        {
            if (showEmptyHint)
            {
                messages.Add(Notice(EmptyHistory, Tone.Hint));
            }

            return;
        }

        int skip = source.Count - shown.Count;
        for (int offset = 0; offset < shown.Count; offset++)
        {
            DialogueMessageView message = shown[offset];
            int index = skip + offset;
            messages.Add(message.FromUser ? UserMessage(message) : AssistantMessage(message, index));
        }
    }

    /// <summary>流式期间当前轮的用户消息：角色标题与正文各成一段。</summary>
    /// <param name="text">用户输入原文。</param>
    public static ChatMessage UserMessage(string text) =>
        new(
            FromUser: true,
            [
                ChatPart.Text.Of([new PageLine(User, Tone.Section)]),
                ChatPart.Text.Of([new PageLine(text, Tone.Normal)]),
            ]);

    /// <summary>用户消息：每个文本段单独成段，保留原始分段与顺序。</summary>
    private static ChatMessage UserMessage(DialogueMessageView message)
    {
        List<ChatPart> parts = [ChatPart.Text.Of([new PageLine(User, Tone.Section)])];
        foreach (DialoguePartView.Text text in message.Parts.OfType<DialoguePartView.Text>())
        {
            if (text.Content.Length > 0)
            {
                parts.Add(ChatPart.Text.Of([new PageLine(text.Content, Tone.Normal)]));
            }
        }

        return new ChatMessage(FromUser: true, parts);
    }

    /// <summary>助手消息：标题、文本、思考与工具调用按原始顺序组织成有序内容段。</summary>
    private static ChatMessage AssistantMessage(DialogueMessageView message, int messageIndex)
    {
        List<ChatPart> parts = [ChatPart.Text.Of([new PageLine(Assistant, Tone.Section)])];
        for (int index = 0; index < message.Parts.Count; index++)
        {
            DialoguePartView part = message.Parts[index];
            string key = $"message:{messageIndex}:part:{index}";
            switch (part)
            {
                case DialoguePartView.Text text when text.Content.Length > 0:
                    parts.Add(ChatPart.Text.Of([new PageLine(text.Content, Tone.Normal)]));
                    break;

                case DialoguePartView.Reasoning reasoning when reasoning.Content.Length > 0:
                    parts.Add(ReasoningBlock(key, reasoning.Content));
                    break;

                case DialoguePartView.ToolCall call:
                    Tone callTone = ToolTone(call.Failed);
                    parts.Add(new ChatPart.Block(
                        key,
                        ToolHeader(call.Name),
                        callTone,
                        ToolBody(call.Name, call.Arguments, call.Result),
                        callTone,
                        Expanded: false));
                    break;

                case DialoguePartView.ToolResult result:
                    Tone resultTone = ToolTone(result.Failed);
                    parts.Add(new ChatPart.Block(
                        $"message:{messageIndex}:result:{index}",
                        ToolResult,
                        resultTone,
                        result.Content,
                        resultTone,
                        Expanded: false));
                    break;
            }
        }

        return new ChatMessage(FromUser: false, parts);
    }

    /// <summary>尾部执行：用户输入与执行状态，失败原因附在状态之后，条数过多时只显示最近一段。</summary>
    private static void AddTail(List<ChatMessage> messages, IReadOnlyList<DialogueTailView> tail)
    {
        IReadOnlyList<DialogueTailView> shown = tail;
        if (shown.Count > TailLimit)
        {
            shown = [.. shown.Skip(shown.Count - TailLimit)];
            messages.Add(Notice(TailOmitted, Tone.Hint));
        }

        foreach (DialogueTailView execution in shown)
        {
            bool live = execution.State.IsLive();
            if (execution.Input.Length > 0)
            {
                messages.Add(Said(true, execution.Input, Tone.Normal) with { Live = live });
            }

            string state = $"〔{Labels.Of(execution.State)}〕";
            string text = execution.Failures.Count == 0
                ? state
                : $"{state}{string.Join('；', execution.Failures)}";
            messages.Add(Said(false, text, ToneTable.Of(execution.State)) with { Live = live });
        }
    }

    /// <summary>一条消息：角色标题与正文合成一段文本，色调随行在这里一次给定。</summary>
    /// <param name="fromUser">是否用户消息。</param>
    /// <param name="text">正文。</param>
    /// <param name="tone">正文色调。</param>
    private static ChatMessage Said(bool fromUser, string text, Tone tone) =>
        new(
            fromUser,
            [
                ChatPart.Text.Of(
                [
                    new PageLine(fromUser ? User : Assistant, Tone.Section),
                    new PageLine(text, tone),
                ]),
            ]);

    /// <summary>一条没有角色标题的提示。</summary>
    /// <param name="text">提示文案。</param>
    /// <param name="tone">提示色调。</param>
    private static ChatMessage Notice(string text, Tone tone) =>
        new(FromUser: false, [ChatPart.Text.Of([new PageLine(text, tone)])]);

    /// <summary>一行字段：标签与取值。</summary>
    private static PageLine Field(string label, string value, Tone tone) =>
        new($"{label}：{value}", tone);
}

/// <summary>会话列表的条目：一条一个会话，给出标识、标题、模型、模式、状态与最近活动，
/// 条目以会话标识为稳定标识并携带选择会话的命令。没有会话时由内容来源另给只读文本段。
/// 助手页左栏与独立会话列表页取同一批条目。</summary>
public static class SessionListLines
{
    /// <summary>还没有会话时的一行提示。</summary>
    public const string Empty = "还没有会话，选择「新建会话」开始对话。";

    /// <summary>会话列表的条目，按端口给出的顺序。</summary>
    /// <param name="sessions">全部会话。</param>
    public static IReadOnlyList<PageEntry> Entries(IReadOnlyList<SessionView> sessions) =>
        [.. sessions.Select(Entry)];

    /// <summary>一个会话的条目：稳定标识取会话标识，动作是选择该会话并回到会话页。</summary>
    /// <param name="session">会话视图。</param>
    public static PageEntry Entry(SessionView session) =>
        new(
            session.Id.Value,
            Text(session),
            AssistantLines.StatusTone(session),
            PageRowAction.Run(
                new PageCommand(PageCommandKind.SelectSession, session.Id.Value),
                PageNames.Assistant));

    /// <summary>选择会话时的一项：标识与标题、模型与状态。</summary>
    /// <param name="session">会话视图。</param>
    public static string PickItem(SessionView session) =>
        $"#{session.Id.DisplayKey} {Truncation.Marked(session.Title, Truncation.TitleLimit)}"
        + $" · {session.Model} · {AssistantLines.Status(session)}";

    /// <summary>一个会话的一条的文本。</summary>
    private static string Text(SessionView session) =>
        $"#{session.Id.DisplayKey} · {Truncation.Marked(session.Title, Truncation.TitleLimit)}"
        + $" · {session.Model} · {session.ModeLabel} · {AssistantLines.Status(session)}"
        + $" · 最近 {Labels.Clock(session.LastActivityAt)}";
}

/// <summary>助手会话动作的结果文案与后台轮次的通知文案，文案只在这里出现。</summary>
public static class AssistantResults
{
    /// <summary>新建会话成功。</summary>
    /// <param name="session">新建的会话。</param>
    public static string Created(SessionView session) => $"已新建会话 {session.Title}。";

    /// <summary>切换模式成功，下一轮生效。</summary>
    /// <param name="mode">模式显示名。</param>
    public static string ModeSwitched(string mode) => $"模式已切换为{mode}，下一轮生效。";

    /// <summary>修改工具清单成功，下一轮生效。</summary>
    /// <param name="count">工具路径条目数。</param>
    public static string ToolsChanged(int count) => $"工具已更新为 {count} 项，下一轮生效。";

    /// <summary>选择会话成功。</summary>
    /// <param name="session">选中的会话。</param>
    public static string Selected(SessionView session) => $"已选择会话 {session.Title}。";

    /// <summary>重命名会话成功。</summary>
    public const string Renamed = "会话已重命名。";

    /// <summary>删除会话成功。</summary>
    public const string Deleted = "会话已删除。";

    /// <summary>已把一条消息交给后台轮次。</summary>
    /// <param name="session">会话标识。</param>
    public static string Sent(TaskId session) => $"已把消息交给 {session.DisplayKey} 的后台轮次。";

    /// <summary>后台轮次完成的一行提示。</summary>
    /// <param name="session">会话标识。</param>
    public static string TurnCompleted(TaskId session) => $"会话 #{session.DisplayKey} 已完成。";

    /// <summary>后台轮次失败的一行提示。</summary>
    /// <param name="session">会话标识。</param>
    /// <param name="errors">失败原因。</param>
    public static string TurnFailed(TaskId session, IReadOnlyList<Error> errors) =>
        $"会话 #{session.DisplayKey} 失败：{string.Join('；', errors.Select(error => error.Description))}";

    /// <summary>后台轮次结束的一行通知：成功与失败各取一句，色调随之给出。</summary>
    /// <param name="arrival">到达事件的会话与失败原因。</param>
    public static (string Text, Tone Tone) TurnNotice(DialogueTurnArrival arrival) =>
        arrival.Succeeded
            ? (TurnCompleted(arrival.Session), Tone.Success)
            : (TurnFailed(arrival.Session, arrival.Errors), Tone.Error);
}
