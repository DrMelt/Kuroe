using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Ability.Runner.GitLab;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.GitLab;

/// <summary>GitLab 节点的执行器能力：类型声明转成执行参数并绑定 GitLab 执行器身份。</summary>
public static class GitLabNodeExecution
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空；已声明权限时拒绝权限外的操作。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory,
        IReadOnlyDictionary<string, GitLabPermissionLevel>? permissions = null) =>
        type is GitLabNodeType node
            ? new ExecutionBinder(
                GitLabExecutionReports.Executor,
                runnerFactory,
                _ => Parameters(node, permissions))
            : null;

    private static ErrorOr<IExecutionParameters> Parameters(
        GitLabNodeType node,
        IReadOnlyDictionary<string, GitLabPermissionLevel>? permissions)
    {
        if (node.Parameters is not { } parameters)
        {
            return Error.Validation(FlowErrorCodes.FlowComposition, "GitLab 节点缺少声明的参数，无法建立执行器。");
        }

        if (!GitLabPermissions.Allows(
            permissions ?? new Dictionary<string, GitLabPermissionLevel>(StringComparer.OrdinalIgnoreCase),
            parameters.Operation))
        {
            return Error.Validation(
                FlowErrorCodes.FlowComposition,
                $"GitLab 操作 {GitLabOperationRequests.Name(parameters.Operation)} 不在已授予的 GitLab 权限范围内。");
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
