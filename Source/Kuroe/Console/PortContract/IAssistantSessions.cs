using ErrorOr;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>一个内置助手会话的只读视图：标题、模型、回复语言、模式与状态由端口给出。
/// 模式键用于切换，模式显示名只作呈现，展示层不自带文案。</summary>
internal sealed record SessionView(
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
/// <param name="Key">模式键，切换时原样交回端口。</param>
/// <param name="Label">模式显示名。</param>
internal sealed record SessionModeView(string Key, string Label);

/// <summary>一条会话历史消息：按原顺序保留各段内容；工具调用已带上配对的结果，未配对的工具结果单独成段。
/// 展示层再决定如何折叠与呈现。</summary>
/// <param name="FromUser">是否用户一方的消息。</param>
/// <param name="Parts">消息内容段，按原顺序。</param>
internal sealed record DialogueMessageView(bool FromUser, IReadOnlyList<DialoguePartView> Parts);

/// <summary>一条会话消息中的一段内容，按种类区分：文本、思考、工具调用与未配对的工具结果各自只携带适用的字段。</summary>
internal abstract record DialoguePartView
{
    /// <summary>文本。</summary>
    /// <param name="Content">文本内容。</param>
    public sealed record Text(string Content) : DialoguePartView;

    /// <summary>模型思考。</summary>
    /// <param name="Content">思考文本。</param>
    public sealed record Reasoning(string Content) : DialoguePartView;

    /// <summary>工具调用，已带上按调用标识配对的结果。</summary>
    /// <param name="Name">工具路径。</param>
    /// <param name="Arguments">实参 JSON，无参时为空对象。</param>
    /// <param name="Result">配对的结果文本，没有配对结果时为空串。</param>
    /// <param name="Failed">结果是否标记失败。</param>
    public sealed record ToolCall(string Name, string Arguments, string Result, bool Failed = false) : DialoguePartView;

    /// <summary>没有与调用配对的工具结果。</summary>
    /// <param name="Content">结果文本。</param>
    /// <param name="Failed">结果是否标记失败。</param>
    public sealed record ToolResult(string Content, bool Failed = false) : DialoguePartView;
}

/// <summary>一段尾部执行：用户输入与执行状态，失败原因原样转交。</summary>
/// <param name="Input">该轮的输入，取不到时为空串。</param>
/// <param name="State">执行状态。</param>
/// <param name="Failures">失败原因。</param>
internal sealed record DialogueTailView(string Input, ExecutionState State, IReadOnlyList<string> Failures);

/// <summary>一次会话历史的读取结果：双方内容、尾部执行与读取错误。读取失败时尾部照常给出。</summary>
internal sealed record DialogueHistoryView(
    IReadOnlyList<DialogueMessageView> Messages,
    IReadOnlyList<DialogueTailView> Tail,
    IReadOnlyList<Error> Errors);

/// <summary>内置助手会话的端口：新建、选择、切换模式、改名、读历史、发送与删除都只转交宿主既有的会话能力。
/// 返回错误集合即动作未生效，会话忙碌与模型未选择的判定在宿主，提示文案与菜单出现条件都不在这一层。</summary>
internal interface IAssistantSessions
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
    /// <param name="id">会话标识。</param>
    ErrorOr<Success> Select(TaskId id);

    /// <summary>切换指定会话的模式，下一轮生效。</summary>
    /// <param name="id">会话标识。</param>
    /// <param name="modeKey">模式键。</param>
    ErrorOr<Success> SelectMode(TaskId id, string modeKey);

    /// <summary>改会话标题。</summary>
    /// <param name="id">会话标识。</param>
    /// <param name="title">新标题。</param>
    ErrorOr<Success> Rename(TaskId id, string title);

    /// <summary>读取会话历史，基础历史不可读时给出错误而尾部照常给出。</summary>
    /// <param name="id">会话标识。</param>
    ErrorOr<DialogueHistoryView> History(TaskId id);

    /// <summary>向会话发送一轮输入，立即返回；轮次在后台继续，结束经通知通道给出。</summary>
    /// <param name="id">会话标识。</param>
    /// <param name="input">输入内容，原样交出。</param>
    Task<ErrorOr<Success>> Send(TaskId id, string input);

    /// <summary>删除会话，运行中的会话先停止。</summary>
    /// <param name="id">会话标识。</param>
    ErrorOr<Success> Delete(TaskId id);

    /// <summary>会话流式更新。可能在后台线程触发，处理方只投递到界面线程。</summary>
    event Action<DialogueStreamUpdate>? StreamChanged;
}