using Microsoft.Agents.AI.Workflows;

namespace Kuroe.Maf.Control;

/// <summary>把 MAF 运行事件转成流程运行事件。步骤生命周期来自实际执行事件，执行器消息事件不参与。</summary>
internal static class MafWorkflowEventTranslator
{
    /// <summary>转换一个事件，不需要处理时为空。</summary>
    internal static MafWorkflowEvent? Translate(
        WorkflowEvent update,
        IReadOnlyDictionary<string, MafWorkflowNode> nodes,
        string startId) =>
        update switch
        {
            WorkflowOutputEvent output => Output(output, nodes),
            ExecutorFailedEvent failed when failed.ExecutorId == startId => new MafWorkflowFailed(
                failed.Data?.ToString() ?? string.Empty),
            ExecutorFailedEvent failed => new MafWorkflowFailed(
                $"MAF 执行器 {failed.ExecutorId} 失败：{failed.Data?.ToString() ?? string.Empty}"),
            WorkflowErrorEvent error => new MafWorkflowFailed(
                error.Exception?.Message ?? error.Data?.ToString() ?? string.Empty),
            _ => null,
        };

    private static MafWorkflowEvent? Output(
        WorkflowOutputEvent output,
        IReadOnlyDictionary<string, MafWorkflowNode> nodes) =>
        output.Data switch
        {
            MafStepStarted started => started,
            MafStepCompleted completed => completed,
            MafStepFailed failed => failed,
            MafContainerFailed failed => failed,
            MafContainerPublication publication => ContainerEvent(nodes, publication),
            _ => null,
        };

    private static MafWorkflowEvent ContainerEvent(
        IReadOnlyDictionary<string, MafWorkflowNode> nodes,
        MafContainerPublication publication) =>
        nodes.TryGetValue(publication.Container.Value, out MafWorkflowNode? node)
            && node.Container is { } container
                ? new MafContainerPublished(container, publication.Revision, publication.Instance)
                : new MafWorkflowFailed($"MAF 容器 {publication.Container.Value} 不在流程定义中。");
}