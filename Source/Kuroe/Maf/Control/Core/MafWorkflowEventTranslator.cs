using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>把 MAF 运行事件转成流程运行事件，执行器标识通过构建时映射还原为节点。</summary>
internal static class MafWorkflowEventTranslator
{
    /// <summary>转换一个事件，不需要处理时为空。</summary>
    internal static MafWorkflowEvent? Translate(
        WorkflowEvent update,
        IReadOnlyDictionary<string, MafWorkflowNode> nodes,
        string startId) =>
        update switch
        {
            WorkflowOutputEvent output when output.Data is MafContainerPublication publication =>
                ContainerEvent(nodes, publication),
            ExecutorInvokedEvent invoked => Node(
                nodes,
                invoked.ExecutorId,
                startId,
                node => node.Step is { } step ? new MafStepStarted(step) : null),
            ExecutorCompletedEvent completed => Node(
                nodes,
                completed.ExecutorId,
                startId,
                node => Completed(node)),
            ExecutorFailedEvent failed when failed.ExecutorId == startId => new MafWorkflowFailed(
                failed.Data?.ToString() ?? string.Empty),
            ExecutorFailedEvent failed => Node(
                nodes,
                failed.ExecutorId,
                startId,
                node => Failed(node, failed.ExecutorId, failed.Data?.ToString() ?? string.Empty)),
            WorkflowErrorEvent error => new MafWorkflowFailed(
                error.Exception?.Message ?? error.Data?.ToString() ?? string.Empty),
            _ => null,
        };

    private static MafStepCompleted? Completed(MafWorkflowNode node) =>
        node.Step is { } step
            ? new MafStepCompleted(step)
            : null;

    private static MafWorkflowEvent ContainerEvent(
        IReadOnlyDictionary<string, MafWorkflowNode> nodes,
        MafContainerPublication publication) =>
        nodes.TryGetValue(publication.Container.Value, out MafWorkflowNode? node)
            && node.Container is { } container
                ? new MafContainerPublished(container, publication.Count)
                : new MafWorkflowFailed($"MAF 容器 {publication.Container.Value} 不在流程定义中。");

    private static MafWorkflowEvent Failed(MafWorkflowNode node, string executor, string reason)
    {
        if (node.Step is { } step)
        {
            return new MafStepFailed(step, reason);
        }

        return node.Container is { } container
            ? new MafContainerFailed(container, reason)
            : new MafWorkflowFailed($"MAF 执行器 {executor} 没有步骤或容器。");
    }

    private static MafWorkflowEvent? Node(
        IReadOnlyDictionary<string, MafWorkflowNode> nodes,
        string executor,
        string startId,
        Func<MafWorkflowNode, MafWorkflowEvent?> create)
    {
        if (executor == startId)
        {
            return null;
        }

        return nodes.TryGetValue(executor, out MafWorkflowNode? node) && node is { } found
            ? create(found)
            : new MafWorkflowFailed($"MAF 执行器 {executor} 不在流程定义中。");
    }
}