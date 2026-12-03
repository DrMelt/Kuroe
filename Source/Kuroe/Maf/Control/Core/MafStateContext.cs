using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>把类型化状态键转换为 MAF 状态读写。</summary>
internal static class MafStateContext
{
    /// <summary>读取状态。</summary>
    internal static ValueTask<T?> ReadAsync<T>(
        this IWorkflowContext context,
        MafStateKey key,
        CancellationToken cancellationToken) =>
        context.ReadStateAsync<T>(key.NameText, key.ScopeText, cancellationToken);

    /// <summary>写入状态。</summary>
    internal static ValueTask WriteAsync<T>(
        this IWorkflowContext context,
        MafStateKey key,
        T value,
        CancellationToken cancellationToken) =>
        context.QueueStateUpdateAsync(key.NameText, value, key.ScopeText, cancellationToken);
}