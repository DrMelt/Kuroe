using ErrorOr;

namespace Kuroe.Application.Contract;

/// <summary>一个内置助手会话的只读视图。</summary>
public sealed record SessionView(
    TaskId Id,
    string Title,
    string Model,
    string Language,
    string ModeKey,
    string ModeLabel,
    TaskState State,
    bool Busy,
    int Rounds,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt);

/// <summary>一种可切换的会话模式：键与显示名。</summary>
public sealed record SessionModeView(string Key, string Label);

/// <summary>一条会话历史消息。</summary>
public sealed record DialogueMessageView(bool FromUser, IReadOnlyList<DialoguePartView> Parts);

/// <summary>一条会话消息中的一段内容。</summary>
public abstract record DialoguePartView
{
    /// <summary>文本。</summary>
    public sealed record Text(string Content) : DialoguePartView;

    /// <summary>模型思考。</summary>
    public sealed record Reasoning(string Content) : DialoguePartView;

    /// <summary>工具调用，已带上按调用标识配对的结果。</summary>
    /// <param name="Name">工具名。</param>
    /// <param name="Arguments">调用参数原文。</param>
    /// <param name="Result">配对的结果正文。</param>
    /// <param name="Failed">结果是否标记失败。</param>
    public sealed record ToolCall(string Name, string Arguments, string Result, bool Failed = false) : DialoguePartView;

    /// <summary>没有与调用配对的工具结果。</summary>
    /// <param name="Content">结果正文。</param>
    /// <param name="Failed">结果是否标记失败。</param>
    public sealed record ToolResult(string Content, bool Failed = false) : DialoguePartView;
}

/// <summary>一段尾部执行。</summary>
public sealed record DialogueTailView(string Input, ExecutionState State, IReadOnlyList<string> Failures);

/// <summary>一次会话历史的读取结果。</summary>
public sealed record DialogueHistoryView(
    IReadOnlyList<DialogueMessageView> Messages,
    IReadOnlyList<DialogueTailView> Tail,
    IReadOnlyList<Error> Errors);

/// <summary>会话运行态的一次增量：输入到达时先给出用户消息，回复增量或可折叠块到达或更新。</summary>
public abstract record DialogueStreamUpdate(TaskId Session)
{
    /// <summary>一轮用户输入已建立。</summary>
    /// <param name="Session">会话标识。</param>
    /// <param name="Text">用户输入原文。</param>
    public sealed record Input(TaskId Session, string Text) : DialogueStreamUpdate(Session);

    /// <summary>回复文本到达一段增量。</summary>
    public sealed record Reply(TaskId Session, string Delta) : DialogueStreamUpdate(Session);

    /// <summary>可折叠块到达或更新。</summary>
    /// <param name="Session">会话标识。</param>
    /// <param name="Key">块的稳定标识。</param>
    /// <param name="Kind">块种类：reasoning 或 tool。</param>
    /// <param name="Text">块正文。</param>
    /// <param name="Level">块的记录级别。</param>
    public sealed record Block(
        TaskId Session,
        string Key,
        string Kind,
        string Text,
        ProcessRecordLevel Level) : DialogueStreamUpdate(Session);
}

/// <summary>内置助手一轮后台对话结束的到达事件内容。</summary>
public sealed record DialogueTurnArrival(TaskId Session, IReadOnlyList<Error> Errors)
{
    /// <summary>本轮是否成功。</summary>
    public bool Succeeded => Errors.Count == 0;
}

/// <summary>内置助手会话的代码接口。</summary>
public interface IAssistantSessions
{
    /// <summary>当前会话视图，没有当前会话时为空。</summary>
    SessionView? Active { get; }

    /// <summary>全部会话，按最近活动排序。</summary>
    IReadOnlyList<SessionView> All();

    /// <summary>可切换的模式，按声明顺序。</summary>
    IReadOnlyList<SessionModeView> Modes { get; }

    /// <summary>按当前全局配置新建会话。</summary>
    ErrorOr<SessionView> Create();

    /// <summary>选择当前会话。</summary>
    ErrorOr<Success> SwitchSession(TaskId id);

    /// <summary>切换指定会话的模式，下一轮生效。</summary>
    ErrorOr<Success> ChangeMode(TaskId id, string modeKey);

    /// <summary>改会话标题。</summary>
    ErrorOr<Success> Rename(TaskId id, string title);

    /// <summary>异步读取会话历史。</summary>
    Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id);

    /// <summary>向会话发送一轮输入，立即返回；轮次在后台继续，结束经通知通道给出。</summary>
    Task<ErrorOr<Success>> Send(TaskId id, string input);

    /// <summary>异步删除会话。</summary>
    Task<ErrorOr<Success>> DeleteAsync(TaskId id);

    /// <summary>会话流式更新。可能在后台线程触发。</summary>
    event Action<DialogueStreamUpdate>? StreamChanged;
}
