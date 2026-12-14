using Kuroe.FlowDescription.Definition.Contract.PortContract;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>容器发布触发：触发端口声明、直接来源与取值终点。</summary>
public sealed record FlowSemanticTrigger(
    Port Port,
    FlowBinding Binding,
    FlowSource Source);