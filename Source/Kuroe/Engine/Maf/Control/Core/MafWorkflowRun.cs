using System.Runtime.CompilerServices;
using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>一次 MAF 运行，事件流来自 MAF 运行期，事件携带执行器对应的节点。</summary>
internal sealed class MafWorkflowRun(
    StreamingRun run,
    IReadOnlyDictionary<string, MafWorkflowNode> nodes,
    string startId) : IMafWorkflowRun
{
    /// <inheritdoc/>
    public async IAsyncEnumerable<MafWorkflowEvent> WatchAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (WorkflowEvent update in run.WatchStreamAsync(cancellationToken).ConfigureAwait(false))
        {
            if (MafWorkflowEventTranslator.Translate(update, nodes, startId) is { } translated)
            {
                yield return translated;
            }
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => run.DisposeAsync();
}