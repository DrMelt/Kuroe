using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Maf.Definition;

/// <summary>步骤执行的一个输入取用：目标端口、取值形状、取值与来源。同一端口可以有多条绑定。</summary>
/// <param name="Port">目标输入端口。</param>
/// <param name="Kind">端口取值种类。</param>
/// <param name="Role">执行角色，由参数端口与可选性派生，只有内容角色进入执行的内容输入。</param>
/// <param name="Required">是否必须给出取值。</param>
/// <param name="DefaultText">省略取值时的回退文本。</param>
/// <param name="Source">来源描述，未给出时由流程控制按上游端口给出。</param>
/// <param name="SourceKey">执行记录使用的来源标识，未给出时使用来源描述。</param>
/// <param name="Text">取到的内容。</param>
/// <param name="UpstreamNode">取值来自的上游节点，取值不来自节点时为空。</param>
public sealed record MafStepInput(
    PortName Port,
    ExecutionPortKind Kind,
    ExecutionPortRole Role,
    bool Required,
    string? DefaultText,
    string? Source,
    string? SourceKey,
    string Text,
    MafNodeId? UpstreamNode)
{
    /// <summary>启动组号，静态输入为负。</summary>
    public int Group { get; init; } = -1;

    /// <summary>来源触发条件。</summary>
    public MafTriggerCondition Condition { get; init; } = MafTriggerCondition.Positive;

    /// <summary>取值来自的上游端口，取值不来自节点端口时为空。</summary>
    public PortName? UpstreamPort { get; init; }

    /// <summary>Context 输入携带的内容，非 Context 输入为空。</summary>
    public IReadOnlyList<MafContextValue> Context { get; init; } = [];

    /// <summary>输入端口是否承载触发值，只有承载触发的绑定按触发条件门控。</summary>
    public bool CarriesTrigger { get; init; }

    /// <summary>输入是否为信号语义，信号输入不进入内容。</summary>
    public bool Signal { get; init; }

    /// <summary>输入在本次执行内容中的顺序。</summary>
    public int Order { get; init; }
}