namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>流程分组事实：路径、标签、成员路径、状态与输出端口。</summary>
public sealed record FlowGroupView(
    string Path,
    string Label,
    IReadOnlyList<string> Members)
{
    /// <summary>父分组的路径，根级分组为空。</summary>
    public string? ParentGroupPath { get; init; }

    /// <summary>分组状态。</summary>
    public FlowItemState State { get; init; } = FlowItemState.Pending;

    /// <summary>分组类型名，模板视图使用。</summary>
    public string? TypeName { get; init; }

    /// <summary>分组输入端口，模板视图使用。</summary>
    public IReadOnlyList<FlowPortView> Inputs { get; init; } = [];

    /// <summary>分组输出端口。</summary>
    public IReadOnlyList<FlowPortView> Outputs { get; init; } = [];

    /// <summary>分组当前进展所属的实例标识。</summary>
    public string Instance { get; init; } = "root";

    /// <summary>分组已建立的实例标识，按建立顺序。</summary>
    public IReadOnlyList<string> Instances { get; init; } = [];

    /// <summary>分组的发布次数上限。</summary>
    public int MaxExecutions { get; init; } = int.MaxValue;

    /// <summary>分组已发布的次数。</summary>
    public int PublicationCount { get; init; }
}