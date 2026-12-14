using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>流程的只读表现视图。实现标识标出由哪一个流程实现给出视图，页面形态标出视图如何组织。</summary>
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

    /// <summary>页面形态。</summary>
    FlowPageShape Page { get; }

    /// <summary>表现段，没有可呈现内容时为空集合。</summary>
    IReadOnlyList<FlowPresentationSection> Sections { get; }

    /// <summary>按步骤路径取顺位，不存在时为空。</summary>
    int? IndexOf(string path);
}