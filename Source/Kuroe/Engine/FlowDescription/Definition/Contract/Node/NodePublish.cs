using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Definition.Contract.Node;

/// <summary>容器的发布配置：输出端口到子树成员端口的映射，以及可选的发布触发端口。</summary>
/// <param name="Trigger">发布触发来源，未给出时由输出来源驱动发布。</param>
/// <param name="Sources">输出端口到子树成员端口的映射。</param>
public sealed record NodePublish(
    PortRef? Trigger,
    IReadOnlyDictionary<PortName, PortRef> Sources);