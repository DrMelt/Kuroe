using Kuroe.FlowDescription.Definition.Contract.Model;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>容器的发布计划：发布来源、门控输入、发布触发与发布上限。</summary>
public sealed record FlowContainerPlan(
    NodePath Path,
    IReadOnlyList<NodePath> Members,
    IReadOnlyList<FlowSemanticInput> Gates,
    FlowSemanticTrigger? PublishTrigger,
    int MaxExecutions);