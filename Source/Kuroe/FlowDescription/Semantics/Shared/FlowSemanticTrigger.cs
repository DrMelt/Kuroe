using Kuroe.FlowDescription.Definition.Shared.Ports;

namespace Kuroe.FlowDescription.Semantics.Shared;

/// <summary>容器发布触发：触发端口声明、直接来源与取值终点。</summary>
public sealed record FlowSemanticTrigger(
    Port Port,
    FlowBinding Binding,
    FlowSource Source);