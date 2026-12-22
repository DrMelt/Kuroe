using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>一段尾部执行：执行快照与该轮输入。输入取执行请求的对话输入端口内容。</summary>
public sealed record DialogueTail(ExecutionSnapshot Execution, string Input);

/// <summary>一次会话历史的读取结果：基础历史来自最后一次可读的恢复数据，基础轮次输入取执行输入端口，
/// 尾部是之后的执行。</summary>
public sealed record DialogueHistory(
    LlmConversation Conversation,
    IReadOnlyList<string> Inputs,
    IReadOnlyList<DialogueTail> Tail,
    IReadOnlyList<Error> Errors);