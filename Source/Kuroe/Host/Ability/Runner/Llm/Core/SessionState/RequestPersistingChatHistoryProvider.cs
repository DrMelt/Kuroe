using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>把每次服务调用的请求消息写入会话历史，服务调用失败时也保留，其余行为委托给内存历史提供者。</summary>
internal sealed class RequestPersistingChatHistoryProvider(InMemoryChatHistoryProvider inner) : ChatHistoryProvider
{
    /// <inheritdoc/>
    public override IReadOnlyList<string> StateKeys => inner.StateKeys;

    /// <inheritdoc/>
    protected override ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default) =>
        new(inner.GetMessages(context.Session));

    /// <inheritdoc/>
    protected override ValueTask InvokedCoreAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default)
    {
        List<ChatMessage> messages = [.. inner.GetMessages(context.Session), .. context.RequestMessages];
        if (context.ResponseMessages is { } responses)
        {
            messages.AddRange(responses);
        }

        inner.SetMessages(context.Session, messages);

        return default;
    }
}