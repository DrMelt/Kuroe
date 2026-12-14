using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Nodes;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Nodes;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>图节点能力的注册表：按节点类型名登记能力工厂，同名覆盖，装配后只读。</summary>
public sealed class GraphNodeCapabilities : IGraphNodeCapabilities
{
    private readonly Dictionary<NodeKind, Entry> _entries = [];

    /// <summary>登记一种节点类型的能力。未给出的能力按空处理。</summary>
    public void Register(
        NodeKind kind,
        Func<INodeType, IExecutionBinder?> execution,
        Func<INodeType, INodeRuntimeFactory?>? runtime = null) =>
        _entries[kind] = new Entry(execution, runtime);

    /// <inheritdoc/>
    public IExecutionBinder? Execution(INodeType type) =>
        _entries.TryGetValue(type.Kind, out Entry? entry) ? entry.Execution(type) : null;

    /// <inheritdoc/>
    public INodeRuntimeFactory? Runtime(INodeType type) =>
        _entries.TryGetValue(type.Kind, out Entry? entry) ? entry.Runtime(type) : null;

    private sealed class Entry(
        Func<INodeType, IExecutionBinder?> execution,
        Func<INodeType, INodeRuntimeFactory?>? runtime)
    {
        public IExecutionBinder? Execution(INodeType type) => execution(type);

        public INodeRuntimeFactory? Runtime(INodeType type) => runtime?.Invoke(type);
    }
}
