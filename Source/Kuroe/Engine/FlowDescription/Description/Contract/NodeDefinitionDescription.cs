namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>定义节点：节点库定义、流程内联定义与容器。所有定义共用统一输出端口表。</summary>
public sealed record NodeDefinitionDescription : NodeDescription
{
    /// <summary>节点名，定义在库里的名字。</summary>
    public required string Name { get; init; }

    /// <summary>节点类型名。</summary>
    public required string Kind { get; init; }

    /// <summary>输入端口声明。</summary>
    public IReadOnlyList<InputPortDescription> Inputs { get; init; } = [];

    /// <summary>输出端口声明，容器输出来源由 <see cref="Publish"/> 给出。</summary>
    public IReadOnlyList<PortDescription> Outputs { get; init; } = [];

    /// <summary>容器发布配置：输出来源与可选发布触发。只用于容器。</summary>
    public PublishDescription? Publish { get; init; }

    /// <summary>容器传入端口对成员的转发方式。只用于容器，键是已声明的输入端口。</summary>
    public IReadOnlyDictionary<string, ForwardModeDescription>? Forwarding { get; init; }

    /// <summary>子节点，非空即容器。</summary>
    public IReadOnlyList<NodeDescription>? Nodes { get; init; }

    /// <summary>输出校验规则表：未写时没有规则。只承载声明，规则成立与端口存在由流程编译判定。</summary>
    public OutputValidationDescription? OutputValidation { get; init; }

    /// <summary>类型参数段：类型专属字段只在这里出现，容器与引擎结构字段都不进入。</summary>
    public NodeParameters Parameters { get; init; } = NodeParameters.Empty;
}