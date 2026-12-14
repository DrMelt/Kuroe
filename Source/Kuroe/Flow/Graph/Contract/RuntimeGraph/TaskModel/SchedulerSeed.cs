using Kuroe.FlowDescription.Definition.Contract.Model;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.TaskModel;

/// <summary>恢复任务时推进循环尚未处理的节点。</summary>
public sealed record SchedulerSeed(
    IReadOnlyList<NodePath> Targets);