using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.Runner.GitHub;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.GitHub;

/// <summary>GitHub 节点的执行器能力：类型声明转成执行参数并绑定 GitHub 执行器身份。</summary>
public static class GitHubNodeExecution
{
    /// <summary>按类型实例建立执行器绑定，类型不匹配时为空；已声明权限时拒绝权限外的操作。</summary>
    public static IExecutionBinder? Bind(
        INodeType type,
        IExecutionRunnerFactory runnerFactory,
        IReadOnlyDictionary<string, GitHubPermissionLevel>? permissions = null) =>
        type is GitHubNodeType node
            ? new ExecutionBinder(
                GitHubExecutionReports.Executor,
                runnerFactory,
                _ => Parameters(node, permissions))
            : null;

    private static ErrorOr<IExecutionParameters> Parameters(
        GitHubNodeType node,
        IReadOnlyDictionary<string, GitHubPermissionLevel>? permissions)
    {
        if (node.Parameters is not { } parameters)
        {
            return Error.Validation(FlowErrorCodes.FlowComposition, "GitHub 节点缺少声明的参数，无法建立执行器。");
        }

        if (!GitHubPermissions.Allows(
            permissions ?? new Dictionary<string, GitHubPermissionLevel>(StringComparer.OrdinalIgnoreCase),
            parameters.Operation))
        {
            return Error.Validation(
                FlowErrorCodes.FlowComposition,
                $"GitHub 操作 {GitHubOperationRequests.Name(parameters.Operation)} 不在已授予的 GitHub App 权限范围内。");
        }

        return new GitHubExecutionParameters
        {
            Operation = parameters.Operation,
            Owner = parameters.Owner,
            Repository = parameters.Repository,
            InstallationId = parameters.InstallationId,
            Fields = parameters.Fields,
            Variables = parameters.Variables,
        };
    }
}
