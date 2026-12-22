using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Conversation;
using Kuroe.Kernel.Execution.Contract.Data;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>Llm 会话历史的读取入口。实现由会话装配承担，读取不接触模型客户端。</summary>
public sealed class ExecutionConversationReader : IExecutionConversationReader
{
    /// <inheritdoc/>
    public ExecutionPayload? RestorePayload(ExecutionData data) => data.Find(AgentSessionCodec.Format);

    /// <inheritdoc/>
    public Task<ErrorOr<ExecutionConversation>> ReadAsync(
        ExecutionPayload restore,
        CancellationToken cancellationToken = default) =>
        SessionFactory.ReadConversationAsync(restore, cancellationToken);
}