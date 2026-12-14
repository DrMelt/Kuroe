using Kuroe.FlowDescription.Definition.Contract.Nodes;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>节点类型的执行器身份：节点类型声明的身份与执行器绑定给出的身份，展示与执行都取这一处结果。</summary>
public static class NodeExecutors
{
    /// <summary>取节点类型声明的执行器身份，类型没有声明时报出。</summary>
    public static ExecutorIdentity Declared(INodeType type) =>
        type is IExecutorIdentitySource source
            ? source.Executor
            : throw new InvalidOperationException($"节点类型 {type.Kind.Value} 没有声明执行器身份。");

    /// <summary>取执行使用的执行器身份。声明与绑定两处不一致时报出，不择一使用。</summary>
    public static ExecutorIdentity Of(INodeType type, IExecutionBinder binder)
    {
        ExecutorIdentity declared = Declared(type);

        return declared == binder.Executor
            ? declared
            : throw new InvalidOperationException(
                $"节点类型 {type.Kind.Value} 声明的执行器 {declared} 与绑定给出的执行器 {binder.Executor} 不一致。");
    }
}