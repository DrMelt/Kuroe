using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.FlowDescription.Compilation.Shared.NodeTypes;
using Kuroe.Host.Ability.Node.Approval;
using Kuroe.Host.Ability.Node.Input;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

namespace Kuroe.ConsoleTui;

/// <summary>ConsoleTui 追加的等待型节点类型：输入与审批的描述以及图能力。经流程装配的节点类型扩展点并入。</summary>
internal static class TuiNodeTypes
{
    /// <summary>把输入与审批节点描述与图能力注册进流程装配。</summary>
    public static void Register(
        INodeTypeDescriptionRegistry types,
        GraphNodeCapabilities capabilities,
        FlowNodeExecutionRunners runners)
    {
        InputNodeTypeDescriptions.RegisterInto(types);
        ApprovalNodeTypeDescriptions.RegisterInto(types);
        FlowNodeExecution.RegisterInteractive(capabilities, runners);
    }
}