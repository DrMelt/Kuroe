using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Maf.Definition;

/// <summary>MAF 容器发布节点：直接成员齐备、门控满足且成员有新版本时发布输出。节点不建立 Kuroe 执行。</summary>
public sealed record MafContainer(
    MafNodeId Id,
    string Label,
    IReadOnlyList<MafNodeId> Members,
    IReadOnlyList<MafContainerGate> Gates,
    IReadOnlyList<MafContainerOutput> Outputs)
{
    /// <summary>容器输入端口声明，展示使用。</summary>
    public IReadOnlyList<MafInputPort> Inputs { get; init; } = [];

    /// <summary>容器在来源流程中的路径。</summary>
    public MafPath Path { get; init; } = MafPath.Of(Label);

    /// <summary>所属容器的展示路径，根级容器为空。</summary>
    public string? GroupPath => Path.Parent?.Value;

    /// <summary>所属容器的标识，根级容器为空。</summary>
    public MafNodeId? ParentContainer { get; init; }

    /// <summary>所属容器的 Trigger 门控来源，空表示没有父实例轮次边界。</summary>
    public MafNodeId? ParentGateSource { get; init; }

    /// <summary>容器自身发布次数上限，未给出时没有上限。</summary>
    public int MaxExecutions { get; init; } = int.MaxValue;

    /// <summary>是否需要生成目标图节点。有动态输出或作为发布容器的直接成员时为真。</summary>
    public bool Publishes { get; init; }

    /// <summary>容器类型名，模板视图使用。</summary>
    public string TypeName { get; init; } = "Container";

    /// <summary>需要随成员发布写入容器的动态输出端口。</summary>
    public IEnumerable<MafContainerOutput> DynamicOutputs => Outputs.Where(output => !output.Constant);

    /// <summary>需要向容器提供内容或门控取值的上游节点。</summary>
    public IEnumerable<MafNodeId> Upstreams =>
        [
            .. DynamicOutputs
                .Select(output => output.SourceNode)
                .OfType<MafNodeId>(),
            .. Gates
                .Select(gate => gate.UpstreamNode)
                .OfType<MafNodeId>(),
        ];
}

/// <summary>容器的一个动态门控：取值来自开始端口或上游节点，只门控本次发布，不驱动发布。</summary>
public sealed record MafContainerGate(
    PortName Port,
    PortName? StartPort,
    MafNodeId? UpstreamNode,
    PortName? UpstreamPort,
    bool CarriesTrigger,
    MafTriggerCondition Condition)
{
    /// <summary>门控端口取值种类，展示使用。</summary>
    public ExecutionPortKind Kind { get; init; } = ExecutionPortKind.Text;
}

/// <summary>容器的一个输出端口：常量输出由语义折叠，动态输出在发布时取来源节点端口。</summary>
public sealed record MafContainerOutput(
    PortName Port,
    ExecutionPortKind Kind,
    bool Trigger,
    bool Constant,
    MafNodeId? SourceNode,
    PortName? SourcePort)
{
    /// <summary>端口固定值，未给出时为空。</summary>
    public string? Value { get; init; }

    /// <summary>端口承载内容的说明，未写时为空。</summary>
    public string? Description { get; init; }

    /// <summary>端口类型名，展示使用。</summary>
    public string? TypeName { get; init; }
}