using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Maf.Compilation.Projection;

/// <summary>执行步骤的装配计划：输入取用、全部上游节点、启动方式、执行上限与产出模式。</summary>
internal sealed record MafStepPlan(
    IReadOnlyList<MafInputPlan> Inputs,
    IReadOnlyList<MafInputPort> DeclaredInputs,
    IReadOnlyList<MafNodeId> Upstreams,
    bool StartsOnStart,
    bool ExternalStart,
    int MaxExecutions,
    MafEmission Emission,
    string? ModelSource);

/// <summary>一个输入绑定的取值计划。</summary>
internal sealed record MafInputPlan(
    InputPort Port,
    MafInputKind Kind,
    string? Text,
    PortName? StartPort,
    MafNodeId? UpstreamNode,
    PortName? UpstreamPort,
    int Group,
    MafTriggerCondition Condition,
    int Order,
    bool CarriesTrigger,
    bool Signal)
{
    /// <summary>输入是否为节点类型的参数端口，参数端口不进入执行内容。</summary>
    public bool Parameter { get; init; }

    /// <summary>取值在装配期确定的输入。</summary>
    internal static MafInputPlan Constant(InputPort port, string text, int order) =>
        new(port, MafInputKind.Constant, text, null, null, null, -1, MafTriggerCondition.Positive, order, false, port.Type.Semantics == PortSemantics.Signal);

    /// <summary>取值来自流程开始输入的输入。开始端口带固定值时，固定值作为动态来源的取值。</summary>
    internal static MafInputPlan Start(
        InputPort port,
        PortName startPort,
        string? text,
        int group,
        MafTriggerCondition condition,
        int order) =>
        new(port, MafInputKind.StartInput, text, startPort, null, null, group, condition, order, port.Optional || condition != MafTriggerCondition.Positive, port.Type.Semantics == PortSemantics.Signal);

    /// <summary>取值来自上游节点交回端口的输入。</summary>
    internal static MafInputPlan Upstream(
        InputPort port,
        MafNodeId step,
        PortName upstreamPort,
        int group,
        MafTriggerCondition condition,
        int order) =>
        new(port, MafInputKind.Upstream, null, null, step, upstreamPort, group, condition, order, port.Optional || condition != MafTriggerCondition.Positive, port.Type.Semantics == PortSemantics.Signal);

    /// <summary>取值来自唯一一次执行产出的运行期常量。</summary>
    internal static MafInputPlan RuntimeConstant(
        InputPort port,
        MafNodeId step,
        PortName upstreamPort,
        int group,
        MafTriggerCondition condition,
        int order) =>
        new(port, MafInputKind.RuntimeConstant, null, null, step, upstreamPort, group, condition, order, port.Optional || condition != MafTriggerCondition.Positive, port.Type.Semantics == PortSemantics.Signal);
}

/// <summary>输入取用的来源种类。</summary>
internal enum MafInputKind
{
    /// <summary>取值在装配期确定。</summary>
    Constant,

    /// <summary>取值来自流程开始输入。</summary>
    StartInput,

    /// <summary>取值来自上游节点交回的端口。</summary>
    Upstream,

    /// <summary>取值来自唯一一次执行产出的运行期常量。</summary>
    RuntimeConstant,
}