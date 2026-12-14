using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>流程模板的只读表现：开始端口、执行步骤、分组、实现标识、页面形态与表现段。
/// 实现标识必填，页面形态与表现段由给出模板的流程实现填入。</summary>
public sealed record FlowTemplateView(
    string Name,
    string? Description,
    IReadOnlyList<FlowStartPortView> StartPorts,
    IReadOnlyList<FlowStepView> Steps,
    IReadOnlyList<FlowGroupView> Groups,
    FlowImplementation Implementation,
    FlowPageShape Page,
    IReadOnlyList<FlowPresentationSection> Sections)
{
    /// <summary>处理该流程的流程实现显示名，未标注时为空。</summary>
    public string? Engine { get; init; }

    /// <summary>列表展示文本：流程名，标注引擎时附上引擎。</summary>
    public string Label => Engine is { Length: > 0 } engine ? $"{Name} · {engine}" : Name;
}