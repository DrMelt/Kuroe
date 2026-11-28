using Kuroe.Maf.Definition;
using Microsoft.Agents.AI.Workflows;
using AgentWorkflow = Microsoft.Agents.AI.Workflows.Workflow;

namespace Kuroe.Maf.Control;

/// <summary>目标图中的一个节点：执行步骤或容器发布节点。</summary>
internal sealed record MafWorkflowNode(MafStep? Step, MafContainer? Container)
{
    internal string Id => Step?.Id.Value ?? Container?.Id.Value ?? string.Empty;
}

/// <summary>构建产物：workflow、执行器标识到节点的映射与开始执行器标识。</summary>
internal sealed record MafWorkflowGraph(
    AgentWorkflow Workflow,
    IReadOnlyDictionary<string, MafWorkflowNode> Nodes,
    string StartId);

/// <summary>把流程定义构造成 MAF workflow：开始执行器接全部入口，节点连接来自定义。</summary>
internal static class MafWorkflow
{
    internal static MafWorkflowGraph Build(
        MafFlowDefinition definition,
        Func<MafStep, MafStepNode> steps,
        Func<MafContainer, MafContainerNode> containers)
    {
        Dictionary<MafNodeId, Executor<MafStepMessage>> executors = [];
        foreach (MafStep step in definition.Steps)
        {
            executors[step.Id] = steps(step);
        }

        foreach (MafContainer container in definition.Containers.Where(container => container.Publishes))
        {
            executors[container.Id] = containers(container);
        }

        MafStartExecutor start = new();
        WorkflowBuilder builder = new(start);
        foreach (MafStep entry in definition.StartSteps())
        {
            builder.AddEdge(start, executors[entry.Id]);
        }

        foreach (MafEdge edge in definition.Edges)
        {
            builder.AddEdge(executors[edge.From], executors[edge.To]);
        }

        Dictionary<string, MafWorkflowNode> nodes = [];
        foreach (MafStep step in definition.Steps)
        {
            nodes[step.Id.Value] = new MafWorkflowNode(step, null);
        }

        foreach (MafContainer container in definition.Containers.Where(container => container.Publishes))
        {
            nodes[container.Id.Value] = new MafWorkflowNode(null, container);
        }

        return new MafWorkflowGraph(
            builder.Build(),
            nodes,
            MafStartExecutor.IdValue);
    }
}