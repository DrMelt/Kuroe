namespace Kuroe.Kernel.Presentation.Shared;

/// <summary>表现段：标题与若干表现元素。流程视图按块组织表现段，段内元素按给出顺序呈现。</summary>
/// <param name="Title">段标题。</param>
/// <param name="Elements">段内元素，按给出顺序。</param>
public sealed record FlowPresentationSection(
    string Title,
    IReadOnlyList<FlowSectionElement> Elements);