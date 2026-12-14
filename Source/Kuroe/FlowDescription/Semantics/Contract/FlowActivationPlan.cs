using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Nodes;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>执行节点的启动计划：启动方式、输入顺序、启动组、静态门限、执行上限与产出模式。</summary>
public sealed record FlowActivationPlan(
    NodePath Path,
    FlowStartMode StartMode,
    bool StartsOnStart,
    IReadOnlyList<FlowSemanticInput> Inputs,
    IReadOnlyList<FlowInputGroup> Groups,
    IReadOnlyList<FlowSemanticInput> StaticInputs,
    int MaxExecutions,
    NodeEmission Emission);