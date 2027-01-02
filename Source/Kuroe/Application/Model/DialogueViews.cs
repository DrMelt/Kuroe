using ErrorOr;

namespace Kuroe.Application.Model;

/// <summary>一个内置助手会话的只读视图。工具清单按换行分隔的工具路径原文给出。</summary>
public sealed record SessionView(
    TaskId Id,
    string Title,
    string Model,
    string Language,
    string ModeKey,
    string ModeLabel,
    string Tools,
    TaskState State,
    bool Busy,
    int Rounds,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt)
{
    /// <summary>会话当前放行的工具路径条目数。</summary>
    public int ToolCount => CountTools(Tools);

    /// <summary>工具清单文本的条目数：换行与逗号都作为分隔符，忽略空白项。</summary>
    /// <param name="tools">工具清单文本。</param>
    public static int CountTools(string? tools) =>
        string.IsNullOrWhiteSpace(tools)
            ? 0
            : tools.Split(
                ['\n', '\r', ',', '，'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
}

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
