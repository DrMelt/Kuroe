
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.StaticGraph;

/// <summary>流程图上展平后的容器：直接成员与直接子容器的组织单元，自身不执行。
/// 容器是发布来源的汇合点：发布来源齐备时容器可被上下游消费。
/// 输出端口经 <see cref="OutputBindings"/> 映射到子树成员端口，运行时按表解析成员产出。</summary>
public sealed record ContainerNode : GraphNode
{
    /// <summary>节点类型的描述实例。</summary>
    public required INodeType Type { get; init; }

    /// <summary>直接子节点：成员与子容器，先根序。层级关系由它给出，标签前缀不承载层级。</summary>
    public required IReadOnlyList<GraphNode> Children { get; init; }

    /// <summary>容器输入端口表。</summary>
    public override IReadOnlyList<InputPort> Inputs { get; init; } = [];

    /// <summary>容器输出端口表。</summary>
    public override IReadOnlyList<Port> Outputs { get; init; } = [];

    /// <summary>容器传入端口对成员的转发方式。</summary>
    public IReadOnlyDictionary<PortName, ForwardMode> Forwarding { get; init; } =
        new Dictionary<PortName, ForwardMode>();

    /// <summary>输出端口到子树内成员端口的映射，编译期解析成成员路径。未声明来源时为空。</summary>
    public override IReadOnlyDictionary<PortName, OutputBinding>? OutputBindings { get; init; }

    /// <summary>发布触发绑定：来源为子树成员的触发端口，未配置时为空。</summary>
    public InputBinding? PublishTrigger { get; init; }
}
