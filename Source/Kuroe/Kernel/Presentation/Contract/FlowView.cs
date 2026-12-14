using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>可构造的流程视图，供不同流程实现共用。实现标识、页面形态与表现段由给出视图的流程实现填入。</summary>
public sealed record FlowView(
    string Name,
    string Kind,
    string? Description,
    IReadOnlyList<FlowPortView> StartPorts,
    IReadOnlyList<FlowStepView> Steps,
    IReadOnlyList<FlowGroupView> Groups,
    FlowImplementation Implementation,
    FlowPageShape Page,
    IReadOnlyList<FlowPresentationSection> Sections) : IFlowView
{
    /// <inheritdoc/>
    public int? IndexOf(string path)
    {
        for (int index = 0; index < Steps.Count; index++)
        {
            if (string.Equals(Steps[index].Path, path, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return null;
    }
}