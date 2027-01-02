using ErrorOr;
using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Presentation.Tests.Presentation;

/// <summary>助手页与会话列表页的呈现：会话页给出标题、模型、回复语言、模式与状态，
/// 对话工作区的会话项与独立会话列表页同出一处，消息以内容行给出角色标题与正文；
/// 历史按用户与助手分区块，助手消息的思考与工具调用给出可折叠块且正文不截断，消息过多时给省略提示，
/// 读取失败先给错误行且尾部照常显示；会话列表一行一会话。全程以端口替身驱动，不启动终端。</summary>
public sealed class AssistantPageTests
{
    /// <summary>替身会话历史读取失败的错误码，只由本用例组的替身给出。</summary>
    private const string StubHistoryReadFailure = "Stub.HistoryReadFailure";

    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    [Fact(DisplayName = "会话页给出会话标题、模型、回复语言、模式与状态")]
    public void SessionPageStatesTheFields()
    {
        StubAssistantSessions assistant = new() { CurrentSession = Session("第一次对话") };
        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == $"会话：{assistant.CurrentSession.Title}");
        Assert.Contains(PageViews.Texts(view), line => line.Text == "模型：示例模型");
        Assert.Contains(PageViews.Texts(view), line => line.Text == "回复语言：zh-CN");
        Assert.Contains(PageViews.Texts(view), line => line.Text == "模式：只读");
        Assert.Contains(PageViews.Texts(view), line => line.Text == "工具：6 项");
        Assert.Contains(PageViews.Texts(view), line => line.Text == $"状态：{AssistantLines.WaitingInput}");
        Assert.Equal(assistant.CurrentSession.Title, view.Name);
    }

    [Fact(DisplayName = "会话页的菜单为发送、切换模型、切换模式、重命名、删除与返回")]
    public void SessionPageOffersTheAssistantCommands()
    {
        StubAssistantSessions assistant = new() { CurrentSession = Session("第一次对话") };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Equal(
            [
                new PageCommand(PageCommandKind.SendMessage, assistant.CurrentSession.Id.Value),
                PageCommand.SwitchModel,
                new PageCommand(PageCommandKind.SwitchMode, assistant.CurrentSession.Id.Value),
                new PageCommand(PageCommandKind.ChangeTools, assistant.CurrentSession.Id.Value),
                new PageCommand(PageCommandKind.RenameSession, assistant.CurrentSession.Id.Value),
                new PageCommand(PageCommandKind.DeleteSession, assistant.CurrentSession.Id.Value),
            ],
            view.Commands);
    }

    [Fact(DisplayName = "会话页给出对话工作区、左栏会话项与输入栏")]
    public void SessionPageBuildsAChatWorkspace()
    {
        StubAssistantSessions assistant = new();
        SessionView current = Session("第一次对话");
        assistant.CurrentSession = current;
        assistant.Sessions.Add(current);
        assistant.Sessions.Add(current with { Id = new TaskId(2), Title = "第二次对话" });
        assistant.HistoryView = new DialogueHistoryView(
            [new DialogueMessageView(true, Text("你好")), new DialogueMessageView(false, Text("你好，需要什么帮助"))],
            [],
            []);

        PageDocument view = Content(assistant).Read(AssistantPath());

        PageChat chat = Assert.IsType<PageContent.ChatPage>(view.Content).Chat;
        Assert.Equal(current.Id.Value, chat.Key);
        Assert.Equal(current.Title, chat.Title);
        Assert.Contains(chat.Header, line => line.Text.StartsWith("模型：", StringComparison.Ordinal));
        Assert.Contains(chat.Header, line => line.Text.StartsWith("模式：", StringComparison.Ordinal));
        Assert.Contains(
            chat.Sessions,
            entry => entry.Text == AssistantLines.NewSessionEntry
                && entry.Action?.Command?.Kind == PageCommandKind.NewSession);

        // 左栏会话项与独立会话列表页同出一处，当前会话只由本页给出的会话标识判定
        Assert.Equal(
            SessionListLines.Entries(assistant.Sessions),
            chat.Sessions.Skip(1));
        Assert.Contains(chat.Sessions.Skip(1), entry => entry.Key == chat.Key);
        Assert.Contains(chat.Sessions.Skip(1), entry => entry.Text.Contains("第二次对话", StringComparison.Ordinal));
        Assert.Contains(chat.Messages, message => message.FromUser && PageViews.Body(message).Text == "你好");
        Assert.Contains(
            chat.Messages,
            message => !message.FromUser && PageViews.Body(message).Text == "你好，需要什么帮助");
        Assert.Equal(new PageCommand(PageCommandKind.SendMessage, current.Id.Value), chat.Composer.Submit);
        Assert.True(chat.Composer.Enabled);
    }

    [Fact(DisplayName = "没有当前会话时对话工作区的输入栏可输入，发送时新建会话")]
    public void ChatWorkspaceAllowsTheComposerWithoutASession()
    {
        StubAssistantSessions assistant = new();

        PageDocument view = Content(assistant).Read(AssistantPath());

        PageChat chat = Assert.IsType<PageContent.ChatPage>(view.Content).Chat;
        Assert.True(chat.Composer.Enabled);
        Assert.Equal(PageCommand.SendMessage, chat.Composer.Submit);
        Assert.Equal(AssistantLines.NewSessionEntry, chat.Sessions[0].Text);
    }

    [Fact(DisplayName = "忙碌会话的对话工作区输入栏禁用并说明本轮执行中")]
    public void ChatWorkspaceDisablesTheComposerWhenBusy()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话", busy: true),
        };
        assistant.Sessions.Add(assistant.CurrentSession);

        PageDocument view = Content(assistant).Read(AssistantPath());

        PageChat chat = Assert.IsType<PageContent.ChatPage>(view.Content).Chat;
        Assert.False(chat.Composer.Enabled);
        Assert.Equal(AssistantLines.ComposerBusy, chat.Composer.DisabledHint);
    }

    [Fact(DisplayName = "对话工作区的消息以内容行给出，角色标题与正文各为一行")]
    public void ChatMessagesAreContentLines()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView(
                [new DialogueMessageView(true, Text("你好")), new DialogueMessageView(false, Text("你好，需要什么帮助"))],
                [],
                []),
        };
        assistant.Sessions.Add(assistant.CurrentSession);

        PageChat chat = Assert.IsType<PageContent.ChatPage>(Content(assistant).Read(AssistantPath()).Content).Chat;

        ChatMessage said = Assert.Single(chat.Messages, message => message.FromUser);
        IReadOnlyList<ChatPart.Text> saidTexts = [.. said.Parts.OfType<ChatPart.Text>()];
        Assert.Equal(AssistantLines.User, saidTexts[0].Lines[0].Text);
        Assert.Equal("你好", saidTexts[^1].Lines[^1].Text);
        Assert.Equal(Tone.Section, saidTexts[0].Lines[0].Tone);
        Assert.Equal(Tone.Normal, saidTexts[^1].Lines[^1].Tone);

        ChatMessage reply = Assert.Single(chat.Messages, message => !message.FromUser);
        IReadOnlyList<ChatPart.Text> replyTexts = [.. reply.Parts.OfType<ChatPart.Text>()];
        Assert.Equal(AssistantLines.Assistant, replyTexts[0].Lines[0].Text);
        Assert.Equal("你好，需要什么帮助", replyTexts[^1].Lines[^1].Text);

        // 正文与标题的色调只由内容层给定一次，界面不再拼另一套文本与色调
        Assert.Equal(Tone.Normal, replyTexts[^1].Lines[^1].Tone);
        Assert.Equal(Tone.Section, replyTexts[0].Lines[0].Tone);
    }

    [Fact(DisplayName = "对话工作区的左栏会话项与独立会话列表页同出一处")]
    public void ChatSessionsReuseTheSessionListEntries()
    {
        StubAssistantSessions assistant = new();
        SessionView current = Session("第一次对话");
        assistant.CurrentSession = current;
        assistant.Sessions.Add(current);
        assistant.Sessions.Add(current with { Id = new TaskId(2), Title = "第二次对话" });

        PageDocument chatPage = Content(assistant).Read(AssistantPath());
        PageDocument listPage = Content(assistant).Read(AssistantPath().Append(PageNames.SessionList));
        PageChat chat = Assert.IsType<PageContent.ChatPage>(chatPage.Content).Chat;

        Assert.Equal(PageViews.Entries(listPage), chat.Sessions.Skip(1));
        Assert.Equal(current.Id.Value, chat.Key);
        Assert.All(chat.Sessions.Skip(1), entry => Assert.Equal(PageNames.Assistant, entry.Action!.AfterRoot));
        Assert.All(chat.Sessions.Skip(1), entry => Assert.Equal(PageCommandKind.SelectSession, entry.Action!.Command!.Kind));
    }

    [Fact(DisplayName = "历史按用户与助手分区块并保留双方文本")]
    public void HistorySplitsUserAndAssistantBlocks()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView(
                [new DialogueMessageView(true, Text("你好")), new DialogueMessageView(false, Text("你好，需要什么帮助"))],
                [],
                []),
        };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line is { Text: AssistantLines.User, Tone: Tone.Section });
        Assert.Contains(PageViews.Texts(view), line => line is { Text: AssistantLines.Assistant, Tone: Tone.Section });
        Assert.Contains(PageViews.Texts(view), line => line.Text == "你好");
        Assert.Contains(PageViews.Texts(view), line => line.Text == "你好，需要什么帮助");
    }

    [Fact(DisplayName = "对话工作区的长消息保留完整文本")]
    public void ChatWorkspaceKeepsFullMessageText()
    {
        string text = new('甲', Truncation.TitleLimit * 2);
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView([new DialogueMessageView(false, Text(text))], [], []),
        };
        assistant.Sessions.Add(assistant.CurrentSession);

        PageChat chat = Assert.IsType<PageContent.ChatPage>(Content(assistant).Read(AssistantPath()).Content).Chat;

        Assert.Contains(chat.Messages, message => PageViews.Body(message).Text == text);
        Assert.DoesNotContain(PageViews.Texts(chat), line => line.Text.Contains(Truncation.Mark, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "对话页面的超长消息不截断，由工作区自行换行")]
    public void ChatPageKeepsLongMessagesUntruncated()
    {
        string text = new('甲', Truncation.TitleLimit * 2);
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView([new DialogueMessageView(true, Text(text))], [], []),
        };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == text);
        Assert.DoesNotContain(
            PageViews.Texts(view),
            line => line.Text.EndsWith(Truncation.Mark, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "助手消息保留完整思考与工具调用并给出默认折叠的块")]
    public void AssistantMessagesCarryFoldedReasoningAndToolBlocks()
    {
        string reasoning = new('想', Truncation.TitleLimit * 2);
        string arguments = "{\"path\":\"README.md\"}";
        string result = new('果', Truncation.TitleLimit * 2);
        DialogueMessageView message = new(
            false,
            [
                new DialoguePartView.Reasoning(reasoning),
                new DialoguePartView.ToolCall("file_read_ReadFile", arguments, result),
                new DialoguePartView.Text("答复"),
            ]);
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView([message], [], []),
        };
        assistant.Sessions.Add(assistant.CurrentSession);

        PageChat chat = Assert.IsType<PageContent.ChatPage>(Content(assistant).Read(AssistantPath()).Content).Chat;

        ChatMessage reply = Assert.Single(chat.Messages, entry => !entry.FromUser);
        Assert.Collection(
            PageViews.Blocks(reply),
            block =>
            {
                Assert.Equal(AssistantLines.Thinking, block.Header);
                Assert.Equal(reasoning, block.Body);
                Assert.False(block.Expanded);
                Assert.DoesNotContain(Truncation.Mark, block.Body, StringComparison.Ordinal);
            },
            block =>
            {
                Assert.Equal(AssistantLines.ToolHeader("file_read_ReadFile"), block.Header);
                Assert.Contains(arguments, block.Body, StringComparison.Ordinal);
                Assert.Contains(result, block.Body, StringComparison.Ordinal);
                Assert.False(block.Expanded);
                Assert.DoesNotContain(Truncation.Mark, block.Body, StringComparison.Ordinal);
            });
        Assert.Equal("答复", PageViews.Body(reply).Text);
    }

    [Fact(DisplayName = "助手消息按思考、文本与工具调用的原始顺序给出内容段")]
    public void AssistantPartsKeepTheirOriginalOrder()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView(
            [
                new DialogueMessageView(
                    false,
                    [
                        new DialoguePartView.Reasoning("先想"),
                        new DialoguePartView.Text("中间"),
                        new DialoguePartView.ToolCall("GetLocalTime", "{}", "结果"),
                    ]),
            ],
            [],
            []),
        };
        assistant.Sessions.Add(assistant.CurrentSession);

        PageChat chat = Assert.IsType<PageContent.ChatPage>(Content(assistant).Read(AssistantPath()).Content).Chat;

        ChatMessage reply = Assert.Single(chat.Messages);
        Assert.Collection(
            reply.Parts,
            part => Assert.IsType<ChatPart.Text>(part),
            part => Assert.Equal("先想", Assert.IsType<ChatPart.Block>(part).Body),
            part => Assert.Equal("中间", Assert.IsType<ChatPart.Text>(part).Lines[0].Text),
            part => Assert.Equal(AssistantLines.ToolHeader("GetLocalTime"), Assert.IsType<ChatPart.Block>(part).Header));
    }

    [Fact(DisplayName = "消息过多时只显示最近一段并给省略提示")]
    public void TooManyMessagesAreCutWithAHint()
    {
        List<DialogueMessageView> messages =
            [.. Enumerable.Range(0, AssistantLines.MessageLimit + 5).Select(index => new DialogueMessageView(true, Text($"第 {index} 条")))];
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView(messages, [], []),
        };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == AssistantLines.MessagesOmitted);
        Assert.Contains(PageViews.Texts(view), line => line.Text == $"第 {AssistantLines.MessageLimit + 4} 条");
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text == "第 0 条");
    }

    [Fact(DisplayName = "尾部执行给出用户输入与执行状态，失败原因附在状态后")]
    public void TailExecutionsStateTheirInputAndOutcome()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView(
                [],
                [new DialogueTailView("再来一轮", ExecutionState.Failed, ["模型调用失败"])],
                []),
        };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == "再来一轮");
        Assert.Contains(
            PageViews.Texts(view),
            line => line.Text.Contains(Labels.Of(ExecutionState.Failed), StringComparison.Ordinal)
                && line.Text.Contains("模型调用失败", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "历史读取失败先给错误行，尾部照常显示")]
    public void HistoryErrorsComeFirstAndTheTailStillShows()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryView = new DialogueHistoryView(
                [],
                [new DialogueTailView("再来一轮", ExecutionState.Running, [])],
                [Error.Failure(StubHistoryReadFailure, "恢复载荷不可读。")]),
        };

        IReadOnlyList<PageLine> lines = PageViews.Texts(Content(assistant).Read(AssistantPath()));

        PageLine error = Assert.Single(lines, line => line.Tone == Tone.Error);
        Assert.Equal($"{AssistantLines.HistoryFailed}恢复载荷不可读。", error.Text);
        Assert.Contains(lines, line => line.Text == "再来一轮");
        Assert.True(lines.ToList().IndexOf(error) < lines.ToList().FindIndex(line => line.Text == "再来一轮"));
    }

    [Fact(DisplayName = "历史整体取不到时只给头部与错误行")]
    public void UnreadableHistoryGivesTheErrorLinesOnly()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = Session("第一次对话"),
            HistoryErrors = [Error.Failure(StubHistoryReadFailure, "没有会话记录。")],
        };

        IReadOnlyList<PageLine> lines = PageViews.Texts(Content(assistant).Read(AssistantPath()));

        Assert.Contains(lines, line => line.Tone == Tone.Error && line.Text.Contains("没有会话记录。", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Text == AssistantLines.EmptyHistory);
    }

    [Fact(DisplayName = "没有当前会话时给一行提示，命令为新建会话")]
    public void MissingSessionPointsAtCreatingOne()
    {
        PageDocument view = Content(new StubAssistantSessions()).Read(AssistantPath());

        Assert.Equal(AssistantLines.NoSession, Assert.Single(PageViews.Texts(view)).Text);
        Assert.Equal([PageCommand.NewSession], view.Commands);
    }

    [Fact(DisplayName = "会话列表一条一个会话，条目带稳定标识与选择命令")]
    public void SessionListShowsOneLinePerSession()
    {
        StubAssistantSessions assistant = new();
        assistant.Sessions.Add(Session("第一次对话"));
        assistant.Sessions.Add(Session("第二次对话"));

        PageDocument view = Content(assistant).Read(AssistantPath().Append(PageNames.SessionList));

        Assert.Equal(2, PageViews.Entries(view).Count);
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains("第一次对话", StringComparison.Ordinal));
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains("第二次对话", StringComparison.Ordinal));
        Assert.Equal([PageCommand.NewSession, PageCommand.SelectSession], view.Commands);
        Assert.Equal(
            assistant.Sessions.Select(session => session.Id.Value),
            PageViews.Entries(view).Select(entry => entry.Action!.Command!.Subject));
        Assert.Equal(
            assistant.Sessions.Select(session => session.Id.Value),
            PageViews.Entries(view).Select(entry => entry.Key));
        Assert.All(PageViews.Entries(view), entry =>
            Assert.Equal(PageCommandKind.SelectSession, entry.Action!.Command!.Kind));
        Assert.All(PageViews.Entries(view), entry => Assert.Equal(PageNames.Assistant, entry.Action!.AfterRoot));
        Assert.Equal(PageNames.SessionList, view.Name);
    }

    [Fact(DisplayName = "会话列表没有会话时只给一行提示文本")]
    public void EmptySessionListStatesIt()
    {
        PageDocument view = Content(new StubAssistantSessions()).Read(AssistantPath().Append(PageNames.SessionList));

        Assert.Equal(SessionListLines.Empty, Assert.Single(PageViews.Texts(view)).Text);
        Assert.Empty(PageViews.Entries(view));
        Assert.IsType<PageSegment.Text>(Assert.Single(PageViews.Segments(view)));
    }

    [Fact(DisplayName = "忙碌会话的状态说明取共享的执行中文案")]
    public void BusySessionsSayTheyAreRunning()
    {
        StubAssistantSessions assistant = new() { CurrentSession = Session("第一次对话", busy: true) };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == $"状态：{AssistantLines.Busy}");
        Assert.Equal(Labels.Of(TaskState.Running), AssistantLines.Busy);
    }

    [Fact(DisplayName = "空闲而任务仍在运行的会话说明在等输入，其余取共享状态文案")]
    public void IdleSessionsWaitingForInputSaySo()
    {
        StubAssistantSessions waiting = new() { CurrentSession = Session("第一次对话") };
        StubAssistantSessions paused = new()
        {
            CurrentSession = Session("第一次对话") with { State = TaskState.Paused },
        };

        Assert.Contains(
            PageViews.Texts(Content(waiting).Read(AssistantPath())),
            line => line.Text == $"状态：{AssistantLines.WaitingInput}");
        Assert.Contains(
            PageViews.Texts(Content(paused).Read(AssistantPath())),
            line => line.Text == $"状态：{Labels.Of(TaskState.Paused)}");
    }

    [Fact(DisplayName = "会话状态的色调由共享色调表按状态给出")]
    public void SessionStatusTonesComeFromTheSharedTable()
    {
        StubAssistantSessions busy = new() { CurrentSession = Session("第一次对话", busy: true) };
        SessionView idle = Session("第一次对话");

        Assert.Equal(ToneTable.Of(TaskState.Running), AssistantLines.StatusTone(busy.CurrentSession));
        Assert.Equal(ToneTable.Of(TaskState.Running), AssistantLines.StatusTone(idle));
        Assert.Equal(
            ToneTable.Of(TaskState.Done),
            AssistantLines.StatusTone(idle with { State = TaskState.Done }));
    }

    [Fact(DisplayName = "会话页的下级页是会话列表，菜单把它排在刷新之前")]
    public void SessionPageOffersTheSessionListAsAChildPage()
    {
        StubAssistantSessions assistant = new() { CurrentSession = Session("第一次对话") };
        PageNavigator navigator = new(Content(assistant), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Children.First(child => child.Name == PageNames.Assistant));

        Assert.Equal(
            [
                PageNames.SessionList,
                PageNames.Refresh,
                CommandLabels.Send,
                CommandLabels.SwitchModel,
                CommandLabels.SwitchMode,
                CommandLabels.ChangeTools,
                CommandLabels.RenameSession,
                CommandLabels.DeleteSession,
                PageNames.Back,
            ],
            navigator.Menu.Select(item => item.Label));

        navigator.Enter(navigator.Children.First(child => child.Name == PageNames.SessionList));

        Assert.Equal(
            [PageNames.Root, PageNames.Assistant, PageNames.SessionList],
            navigator.Path.Keys);
        Assert.Equal(PageNames.SessionList, navigator.Path.Leaf);
    }

    /// <summary>纯文本消息的内容段。</summary>
    private static IReadOnlyList<DialoguePartView> Text(string text) =>
        [new DialoguePartView.Text(text)];

    /// <summary>助手页的层级路径。</summary>
    private static PagePath AssistantPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Assistant);

    /// <summary>按用例构造一个会话视图。</summary>
    private static SessionView Session(string title, bool busy = false) =>
        StubAssistantSessions.Session(title, busy);

    /// <summary>装配一个内容来源，助手端口由用例给出，其余端口给空替身。</summary>
    private static PageSource Content(StubAssistantSessions assistant) =>
        new(TestSession.Of(assistant: assistant));
}
