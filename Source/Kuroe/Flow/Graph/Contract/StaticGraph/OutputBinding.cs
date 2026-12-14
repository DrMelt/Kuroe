using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.StaticGraph;

/// <summary>输出端口的来源：子树内成员的节点路径与来源端口。</summary>
public readonly record struct OutputBinding(NodePath Source, PortName Port);
