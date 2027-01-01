using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.Runner.Forgejo;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点的执行器能力：类型声明转成执行参数并绑定 Forgejo 执行器身份。</summary>
public static class ForgejoNodeExecution
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is ForgejoNodeType node
            ? new ExecutionBinder(
                ForgejoExecutionReports.Executor,
                runnerFactory,
                _ => Parameters(node))
            : null;

    private static ErrorOr<IExecutionParameters> Parameters(ForgejoNodeType node)
    {
        if (node.Parameters is not { } parameters)
        {
            return Error.Validation(FlowErrorCodes.FlowComposition, "Forgejo 节点缺少声明的参数，无法建立执行器。");
        }

        return new ForgejoExecutionParameters
        {
            Operation = parameters.Operation,
            Owner = parameters.Owner,
            Repository = parameters.Repository,
            Fields = parameters.Fields,
            Variables = parameters.Variables,
        };
    }
}
