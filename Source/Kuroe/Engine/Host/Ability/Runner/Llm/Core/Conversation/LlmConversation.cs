using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;

namespace Kuroe.Host.Ability.Runner.Llm.Conversation;

/// <summary>一条 Llm 会话消息的角色。</summary>
public enum LlmMessageRole
{
    /// <summary>用户输入。</summary>
    User,

    /// <summary>助手回复。</summary>
    Assistant,

    /// <summary>系统消息。</summary>
    System,

    /// <summary>工具结果消息。</summary>
    Tool,

    /// <summary>其它角色。</summary>
    Other,
}

/// <summary>工具调用标识：模型为一次工具调用给出的标识，工具调用与工具结果据此配对。</summary>
public readonly record struct LlmToolCallId(string Value)
{
    /// <summary>标识的文本形式。</summary>
    public override string ToString() => Value;
}

/// <summary>一条会话消息中的一段内容，按种类区分：文本、思考、工具调用、工具结果与其它内容各自只携带适用的字段。
/// 展示层决定是否显示。</summary>
public abstract record LlmContentPart
{
    /// <summary>文本。</summary>
    /// <param name="Content">文本内容。</param>
    public sealed record Text(string Content) : LlmContentPart;

    /// <summary>模型思考文本。</summary>
    /// <param name="Content">思考文本。</param>
    public sealed record Reasoning(string Content) : LlmContentPart;

    /// <summary>工具调用。</summary>
    /// <param name="Name">工具路径，模型调用名已按工具集合还原。</param>
    /// <param name="Arguments">实参 JSON，无参时为空对象。</param>
    /// <param name="CallId">调用标识，与工具结果配对。</param>
    public sealed record ToolCall(
        ToolName Name,
        string Arguments,
        LlmToolCallId CallId) : LlmContentPart;

    /// <summary>工具结果。</summary>
    /// <param name="CallId">调用标识，对应一次工具调用。</param>
    /// <param name="Content">结果文本。</param>
    public sealed record ToolResult(
        LlmToolCallId CallId,
        string Content) : LlmContentPart;

    /// <summary>其它内容。</summary>
    public sealed record Other : LlmContentPart;
}

/// <summary>一条 Llm 会话消息的来源：用户输入端口进入的消息与执行器注入的消息各自可辨，展示层据此决定是否显示。</summary>
public enum LlmMessageOrigin
{
    /// <summary>没有来源标记，旧恢复数据中的消息按此给出。</summary>
    None,

    /// <summary>由执行输入端口进入模型的输入消息。</summary>
    Input,

    /// <summary>由执行器注入的轮次指令或补交要求，不属于用户输入。</summary>
    Runtime,
}

/// <summary>一条 Llm 会话消息。</summary>
public sealed record LlmMessage(
    LlmMessageRole Role,
    IReadOnlyList<LlmContentPart> Parts,
    LlmMessageOrigin Origin = LlmMessageOrigin.None);

/// <summary>一次 Llm 执行保存的会话历史。消息按原始顺序排列，内容不过滤。</summary>
public sealed record LlmConversation(IReadOnlyList<LlmMessage> Messages)
{
    /// <summary>没有可读历史。</summary>
    public static LlmConversation Empty { get; } = new([]);
}
