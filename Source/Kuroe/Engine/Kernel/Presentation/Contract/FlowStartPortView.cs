namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>开始端口的形状、输入来源与宿主绑定。</summary>
public sealed record FlowStartPortView(
    string Name,
    string Kind,
    string? Description,
    string? Default,
    string? Value,
    FlowStartKind InputKind,
    string? HostInput)
{
    /// <summary>开始端口是否为运行期常量。</summary>
    public bool Constant { get; init; }
}
