using Kuroe.FlowDescription.Definition.Shared.Model;

namespace Kuroe.FlowDescription.Semantics.Shared;

/// <summary>容器的发布计划：直接成员、门控输入与发布上限。</summary>
public sealed record FlowContainerPlan(
    NodePath Path,
    IReadOnlyList<NodePath> Members,
    IReadOnlyList<FlowSemanticInput> Gates,
    int MaxExecutions);