using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Model;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>一条流程的语言解析结果：流程定义、全部节点解析、启动计划与诊断。</summary>
public sealed record FlowSemantics(
    FlowDefinition Definition,
    IReadOnlyList<FlowSemanticNode> Nodes,
    IReadOnlyDictionary<NodePath, FlowActivationPlan> Activations,
    IReadOnlyDictionary<NodePath, FlowContainerPlan> Containers,
    IReadOnlyList<FlowSemanticDiagnostic> Diagnostics)
{
    /// <summary>是否没有解析诊断。</summary>
    public bool IsValid => Diagnostics.Count == 0;

    /// <summary>全部执行节点，按先根序。</summary>
    public IEnumerable<FlowSemanticNode> Executables => Nodes.Where(node => node.IsExecutable);

    /// <summary>按路径取节点解析，不存在时为空。</summary>
    public FlowSemanticNode? Find(NodePath path) =>
        Nodes.FirstOrDefault(node => node.Path == path);

    /// <summary>按路径取执行节点启动计划，不存在时为空。</summary>
    public FlowActivationPlan? Activation(NodePath path) =>
        Activations.GetValueOrDefault(path);

    /// <summary>按路径取容器发布计划，不存在时为空。</summary>
    public FlowContainerPlan? Container(NodePath path) =>
        Containers.GetValueOrDefault(path);
}