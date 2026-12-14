using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Nodes;
using Kuroe.Maf.Compilation.Contract;

namespace Kuroe.Maf.Compilation;

/// <summary>MAF 步骤执行能力的注册表：按节点类型名登记执行器绑定，同名覆盖，装配后只读。</summary>
public sealed class MafNodeExecutions : IMafNodeExecutions
{
    private readonly Dictionary<NodeKind, Func<INodeType, IExecutionBinder?>> _entries = [];

    /// <summary>登记一种节点类型的执行器绑定。</summary>
    public void Register(
        NodeKind kind,
        Func<INodeType, IExecutionBinder?> execution) =>
        _entries[kind] = execution;

    /// <inheritdoc/>
    public IExecutionBinder? Execution(INodeType type) =>
        _entries.TryGetValue(type.Kind, out Func<INodeType, IExecutionBinder?>? execution)
            ? execution(type)
            : null;
}
