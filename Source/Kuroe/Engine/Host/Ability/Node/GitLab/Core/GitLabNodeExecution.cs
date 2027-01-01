using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.Runner.GitLab;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.GitLab;

/// <summary>GitLab 节点的执行器能力：类型声明转成执行参数并绑定 GitLab 执行器身份。</summary>
public static class GitLabNodeExecution
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is GitLabNodeType node
            ? new ExecutionBinder(
                GitLabExecutionReports.Executor,
                runnerFactory,
                _ => Parameters(node))
            : null;

    private static ErrorOr<IExecutionParameters> Parameters(GitLabNodeType node)
    {
        if (node.Parameters is not { } parameters)
        {
            return Error.Validation(FlowErrorCodes.FlowComposition, "GitLab 节点缺少声明的参数，无法建立执行器。");
        }

        return new GitLabExecutionParameters
        {
            Operation = parameters.Operation,
            Namespace = parameters.Namespace,
            Project = parameters.Project,
            Fields = parameters.Fields,
            Variables = parameters.Variables,
        };
    }
}
