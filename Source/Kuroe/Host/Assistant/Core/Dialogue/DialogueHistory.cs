using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Conversation;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>一次会话历史的读取结果：基础历史来自最后一次可读的会话载荷，尾部是之后的执行。</summary>
public sealed record DialogueHistory(
    ExecutionConversation Conversation,
    IReadOnlyList<ExecutionSnapshot> Tail,
    IReadOnlyList<Error> Errors);