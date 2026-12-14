using ErrorOr;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Command;

/// <summary>命令节点的执行器能力：类型声明本身就是执行参数。</summary>
public static class CommandNodeExecution
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is CommandNodeType node
            ? new ExecutionBinder(
                CommandExecutionReports.Executor,
                runnerFactory,
                _ => node.Parameters is { } value
                    ? (ErrorOr<IExecutionParameters>)value
                    : Error.Validation(
                    FlowErrorCodes.FlowComposition,
                    "命令执行节点缺少 Program 声明，无法建立执行器。"))
            : null;
}