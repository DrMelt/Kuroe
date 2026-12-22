using Kuroe.Kernel.TaskModel.Contract;

using Kuroe.FlowDescription.Definition.Contract.Node;

namespace Kuroe.FlowDescription.Definition.Contract.PortContract;

/// <summary>输入端口声明：名字、类型、说明、默认值与可选性。类型决定来源产出如何进入本节点。
/// 容器与执行节点共用。输入由引用处的 <see cref="NodeSpec.Bindings"/> 或 <see cref="NodeSpec.From"/> 提供值，
/// 容器传入端口对成员的作用由容器的 <see cref="NodeSpec.Forwarding"/> 声明。
/// 可选输入可以不出现在每个 <see cref="NodeSpec.From"/> 组中，也可以没有来源。</summary>
public readonly record struct InputPort
{
    /// <summary>声明一个输入端口，未写类型时取 <see cref="PortTypes.Text"/>。</summary>
    public InputPort(
        PortName name,
        PortType? type = null,
        string? description = null,
        string? defaultValue = null,
        bool optional = false)
    {
        Name = name;
        Type = type ?? PortTypes.Text;
        Description = description;
        Default = defaultValue;
        Optional = optional;
    }

    /// <summary>端口名。</summary>
    public PortName Name { get; init; }

    /// <summary>端口类型。</summary>
    public PortType Type { get; init; }

    /// <summary>端口承载内容的说明，未写时为空。</summary>
    public string? Description { get; init; }

    /// <summary>默认值，未写时为空。</summary>
    public string? Default { get; init; }

    /// <summary>输入是否可缺省：可选输入不要求每个 From 组覆盖，也不需要来源。</summary>
    public bool Optional { get; init; }

    /// <summary>端口名的文本形式。</summary>
    public override string ToString() => Name.Value;
}