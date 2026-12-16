using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Description.Contract.Reporting;

/// <summary>节点错误的作用域：节点库定义或某条流程。条目写下的标识与说明在此拼成统一错误文本，
/// 作用域与节点标识同时写入错误元数据，供判定按结构化定位取用。</summary>
public readonly record struct NodeScope
{
    /// <summary>错误元数据里的作用域种类键：节点库为 library，流程为 flow。</summary>
    public const string ScopeKey = FlowErrors.ScopeKey;

    /// <summary>错误元数据里的流程名键。</summary>
    public const string FlowKey = FlowErrors.FlowKey;

    /// <summary>错误元数据里的节点定位键，取节点在节点库或流程里的标识路径。</summary>
    public const string NodeKey = "node";

    /// <summary>节点库作用域在元数据里的取值。</summary>
    public const string LibraryScope = "library";

    /// <summary>流程作用域在元数据里的取值。</summary>
    public const string FlowScope = "flow";

    private NodeScope(string name, bool isLibrary)
    {
        Name = name;
        IsLibrary = isLibrary;
    }

    /// <summary>节点库定义的作用域。</summary>
    public static NodeScope Library { get; } = new("节点库", true);

    /// <summary>一条流程的作用域，name 是流程名。</summary>
    public static NodeScope Flow(string name) => new(name, false);

    /// <summary>作用域名：库作用域是固定文本，流程作用域是流程名。</summary>
    public string Name { get; }

    /// <summary>是否节点库定义的作用域。</summary>
    public bool IsLibrary { get; }

    /// <summary>作用域内一个节点的错误，带作用域与节点定位元数据。</summary>
    public Error Node(string node, string message) =>
        Error.Validation(FlowErrorCodes.FlowEntry, IsLibrary
            ? $"节点库定义 {node}：{message}"
            : $"流程 {Name} 的节点 {node}：{message}", Metadata(node));

    /// <summary>作用域内一个已有的节点错误，保留错误码与说明并补上作用域与节点定位元数据。</summary>
    public Error At(string node, Error error) =>
        Error.Validation(error.Code, error.Description, Metadata(node));

    /// <summary>定位元数据：节点库作用域不写流程名，流程作用域写出流程名。</summary>
    private Dictionary<string, object> Metadata(string node)
    {
        Dictionary<string, object> metadata = new()
        {
            [ScopeKey] = IsLibrary ? LibraryScope : FlowScope,
            [NodeKey] = node,
        };
        if (!IsLibrary)
        {
            metadata[FlowKey] = Name;
        }

        return metadata;
    }
}
