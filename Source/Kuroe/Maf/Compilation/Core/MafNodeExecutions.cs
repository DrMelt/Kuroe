using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Maf.Compilation.Shared;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Compilation;

/// <summary>MAF 步骤执行能力的注册表：按节点类型名登记执行器绑定与可选输出投影，同名覆盖，装配后只读。</summary>
public sealed class MafNodeExecutions : IMafNodeExecutions
{
    private readonly Dictionary<NodeKind, Entry> _entries = [];

    /// <summary>登记一种节点类型的执行能力。</summary>
    public void Register(
        NodeKind kind,
        Func<INodeType, IExecutionBinder?> execution,
        Func<INodeType, IMafStepOutputProjection?>? projection = null) =>
        _entries[kind] = new Entry(execution, projection);

    /// <inheritdoc/>
    public IExecutionBinder? Execution(INodeType type) =>
        _entries.TryGetValue(type.Kind, out Entry? entry)
            ? entry.Execution(type)
            : null;

    /// <inheritdoc/>
    public IMafStepOutputProjection? Projection(INodeType type) =>
        _entries.TryGetValue(type.Kind, out Entry? entry)
            ? entry.Projection?.Invoke(type)
            : null;

    private sealed record Entry(
        Func<INodeType, IExecutionBinder?> Execution,
        Func<INodeType, IMafStepOutputProjection?>? Projection);
}
