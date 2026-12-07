using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Host.Ability.Node.Input;

/// <summary>输入节点的执行器能力：从类型实例上的声明建立参数。</summary>
public static class InputExecutionBinding
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is InputNodeType node
            ? new ExecutionBinder(
                InputExecutionReports.Executor,
                runnerFactory,
                context => new InputExecutionParameters(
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