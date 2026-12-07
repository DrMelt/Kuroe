using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Host.Ability.Node.Approval;

/// <summary>审批节点的执行器能力：从类型实例上的声明建立参数。</summary>
public static class ApprovalExecutionBinding
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is ApprovalNodeType node
            ? new ExecutionBinder(
                ApprovalExecutionReports.Executor,
                runnerFactory,
                context => new ApprovalExecutionParameters(
                    node.Parameters?.Question,
                    StepPath(context.Step)))
            : null;

    private static FlowStepPath StepPath(ExecutionStepId step) =>
        new(
        [
            .. step.Value
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(level => Uri.UnescapeDataString(level)),
        ]);
}