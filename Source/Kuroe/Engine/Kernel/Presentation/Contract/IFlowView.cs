using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>流程的只读事实视图。实现标识标出由哪一个流程实现给出视图，属性给出流程级的领域事实。</summary>
public interface IFlowView
{
    /// <summary>流程名。</summary>
    string Name { get; }

    /// <summary>流程种类。</summary>
    string Kind { get; }

    /// <summary>流程说明，未写时为空。</summary>
    string? Description { get; }

    /// <summary>开始端口。</summary>
    IReadOnlyList<FlowPortView> StartPorts { get; }

    /// <summary>步骤列表，按流程顺位排列。</summary>
    IReadOnlyList<FlowStepView> Steps { get; }

    /// <summary>分组或容器列表。</summary>
    IReadOnlyList<FlowGroupView> Groups { get; }

    /// <summary>给出该视图的流程实现标识。</summary>
    FlowImplementation Implementation { get; }

    /// <summary>流程级的领域属性，供展示层自行组织文案与结构。</summary>
    IReadOnlyList<FlowAttributeView> Attributes => [];

    /// <summary>按步骤路径取顺位，不存在时为空。</summary>
    int? IndexOf(string path);
}
