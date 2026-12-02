using Kuroe.FlowDescription.Definition.Shared.Ports;

namespace Kuroe.FlowDescription.Semantics.Shared;

/// <summary>一个输出端口的来源解析：端口声明、发布来源与来源终点。固定值输出没有发布来源，动态执行产出没有静态终点。</summary>
public sealed record FlowSemanticOutput(Port Port, FlowBinding? Binding, FlowSource? Source);