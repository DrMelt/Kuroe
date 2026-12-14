using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.FlowDescription.Definition.Contract.Nodes;
using Kuroe.Host.Ability.Node.Input;
using NodeInputExecution = Kuroe.Host.Ability.Node.Input.InputExecutionBinding;

namespace Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

/// <summary>输入节点的执行器能力与图能力注册。</summary>
public static class InputNodeExecution
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        NodeInputExecution.Bind(type, runnerFactory);

    /// <summary>把输入节点的执行器登记进图能力映射。</summary>
    public static void RegisterGraph(
        GraphNodeCapabilities capabilities,
        IExecutionRunnerFactory runnerFactory) =>
        capabilities.Register(
            InputNodeTypes.Name,
            type => Bind(type, runnerFactory));
}
