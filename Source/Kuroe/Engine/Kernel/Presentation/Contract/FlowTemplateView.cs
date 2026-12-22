using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>流程模板的只读事实：开始端口、执行步骤、分组、实现标识与流程级属性。</summary>
public sealed record FlowTemplateView(
    string Name,
    string? Description,
    IReadOnlyList<FlowStartPortView> StartPorts,
    IReadOnlyList<FlowStepView> Steps,
    IReadOnlyList<FlowGroupView> Groups,
    FlowImplementation Implementation)
{
    /// <summary>流程种类，如 graph、maf、code；未标注时为空。</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>处理该流程的流程实现显示名，未标注时为空。</summary>
    public string? Engine { get; init; }

    /// <summary>流程级的领域属性，供展示层自行组织文案与结构。</summary>
    public IReadOnlyList<FlowAttributeView> Attributes { get; init; } = [];
}
