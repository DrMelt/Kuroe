namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>表现段：标题、输入呈现方式与若干表现元素。流程视图按块组织表现段，段内元素按给出顺序呈现。</summary>
/// <param name="Title">段标题。</param>
/// <param name="Elements">段内元素，按给出顺序。</param>
public sealed record FlowPresentationSection(
    string Title,
    IReadOnlyList<FlowSectionElement> Elements)
{
    /// <summary>在公有输入分组之外追加的输入呈现方式，未给出时不追加。</summary>
    public FlowInputPresentation InputPresentation { get; init; } = FlowInputPresentation.None;
}
