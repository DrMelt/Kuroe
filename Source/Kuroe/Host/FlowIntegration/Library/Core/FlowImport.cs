using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>导入带来的一项变更。</summary>
public enum FlowImportChangeAction
{
    /// <summary>新增。</summary>
    Add,

    /// <summary>覆盖。</summary>
    Replace,

    /// <summary>移除。</summary>
    Remove,
}

/// <summary>变更针对的对象种类。</summary>
public enum FlowImportChangeKind
{
    /// <summary>流程文件。</summary>
    File,

    /// <summary>流程。</summary>
    Flow,

    /// <summary>节点定义。</summary>
    Node,
}

/// <summary>一次导入带来的一项变更：动作、对象种类与名称。</summary>
/// <param name="Action">动作。</param>
/// <param name="Kind">对象种类。</param>
/// <param name="Name">对象名称或文件相对路径。</param>
public sealed record FlowImportChange(FlowImportChangeAction Action, FlowImportChangeKind Kind, string Name)
{
    /// <summary>一条变更的展示文本。</summary>
    public string Text => $"{Verb} {Name}";

    private string Verb => (Action, Kind) switch
    {
        (FlowImportChangeAction.Add, FlowImportChangeKind.File) => "新增文件",
        (FlowImportChangeAction.Add, FlowImportChangeKind.Flow) => "新增流程",
        (FlowImportChangeAction.Add, FlowImportChangeKind.Node) => "新增节点",
        (FlowImportChangeAction.Replace, FlowImportChangeKind.File) => "覆盖文件",
        (FlowImportChangeAction.Replace, FlowImportChangeKind.Flow) => "覆盖流程",
        (FlowImportChangeAction.Replace, FlowImportChangeKind.Node) => "覆盖节点",
        (FlowImportChangeAction.Remove, FlowImportChangeKind.File) => "移除文件",
        (FlowImportChangeAction.Remove, FlowImportChangeKind.Flow) => "移除流程",
        (FlowImportChangeAction.Remove, FlowImportChangeKind.Node) => "移除节点",
        _ => throw new InvalidOperationException($"未知的变更动作与对象种类组合：{Action} {Kind}。"),
    };
}

/// <summary>一次导入的结果：安装目标的绝对路径、导入的流程与节点定义、结构化的变更与变更展示文本。</summary>
public sealed record FlowImport(
    string Target,
    IReadOnlyList<FlowName> Flows,
    IReadOnlyList<string> Nodes,
    IReadOnlyList<FlowImportChange> Changes)
{
    /// <summary>变更说明文本，逐项渲染结构化变更。</summary>
    public IReadOnlyList<string> Notes => [.. Changes.Select(change => change.Text)];
}
