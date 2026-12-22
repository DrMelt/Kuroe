using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>一个输出端口的来源解析：端口声明、产出方、发布来源与来源终点。固定值输出没有发布来源，动态执行产出没有静态终点。</summary>
public sealed record FlowSemanticOutput(
    Port Port,
    NodeOutputOrigin Origin,
    FlowBinding? Binding,
    FlowSource? Source);
