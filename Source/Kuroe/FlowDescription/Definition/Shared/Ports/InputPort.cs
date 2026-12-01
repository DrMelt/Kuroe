using Kuroe.Kernel.Tasks.Shared;

using Kuroe.FlowDescription.Definition.Shared.Nodes;

namespace Kuroe.FlowDescription.Definition.Shared.Ports;

/// <summary>输入端口声明：名字、类型、说明、默认值与执行角色。类型决定来源产出如何进入本节点。
/// 容器与执行节点共用。输入由引用处的 <see cref="NodeSpec.Bindings"/> 或 <see cref="NodeSpec.From"/> 提供值，
/// 容器传入端口对成员的作用由容器的 <see cref="NodeSpec.Forwarding"/> 声明。</summary>
public readonly record struct InputPort
{
    /// <summary>声明一个输入端口，未写类型时取 <see cref="PortTypes.Text"/>，未写角色时按内容。</summary>
    public InputPort(
        PortName name,
        PortType? type = null,
        string? description = null,
        string? defaultValue = null,
        InputRole? role = null)
    {
        Name = name;
        Type = type ?? PortTypes.Text;
        Description = description;
        Default = defaultValue;
        Role = role ?? InputRole.Content;
    }

    /// <summary>端口名。</summary>
    public PortName Name { get; init; }

    /// <summary>端口类型。</summary>
    public PortType Type { get; init; }

    /// <summary>端口承载内容的说明，未写时为空。</summary>
    public string? Description { get; init; }

    /// <summary>默认值，未写时为空。</summary>
    public string? Default { get; init; }

    /// <summary>执行角色：内容、配置或控制。</summary>
    public InputRole Role { get; init; }

    /// <summary>端口名的文本形式。</summary>
    public override string ToString() => Name.Value;
}