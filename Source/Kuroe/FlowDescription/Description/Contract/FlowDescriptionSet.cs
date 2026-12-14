namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>编译输入的流程描述：节点库定义与流程的组合，保留来源写下的形态，不构造模型。
/// 输出端口在所有节点上使用同一形状，节点类别只决定来源作用域。</summary>
public sealed record FlowDescriptionSet(
    IReadOnlyList<NodeDefinitionDescription> Nodes,
    IReadOnlyList<FlowEntry> Flows);