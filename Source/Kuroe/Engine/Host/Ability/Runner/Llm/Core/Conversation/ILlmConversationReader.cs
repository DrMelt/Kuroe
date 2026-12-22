using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Data;

namespace Kuroe.Host.Ability.Runner.Llm.Conversation;

/// <summary>从执行数据读取 Llm 会话历史。读取不发起模型请求，不决定展示方式。</summary>
public interface ILlmConversationReader
{
    /// <summary>取执行数据中用于会话历史的会话载荷，没有时为空。</summary>
    ExecutionPayload? RestorePayload(ExecutionData data);

    /// <summary>读取一份会话载荷中的会话历史。格式不受支持或数据损坏时返回错误。</summary>
    Task<ErrorOr<LlmConversation>> ReadAsync(
        ExecutionPayload restore,
        CancellationToken cancellationToken = default);
}
