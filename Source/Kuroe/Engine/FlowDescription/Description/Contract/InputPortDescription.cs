namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>输入端口条目：执行节点与容器共用。Type 是已注册的端口类型名。
/// 值由 <see cref="NodeDescription.Bindings"/> 或 <see cref="NodeDescription.From"/> 提供。
/// Optional 表示输入可以不出现在每个 From 组中，也可以没有来源。容器输入用 Optional 标记门控输入。</summary>
public sealed record InputPortDescription(
    string Name,
    string? Type = null,
    string? Description = null,
    string? Default = null,
    bool Optional = false);