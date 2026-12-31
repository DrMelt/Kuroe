using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.GitLab;

/// <summary>为 GitLab 执行建立运行器。</summary>
public sealed class GitLabExecutionRunnerFactory(
    IGitLabApiClient client,
    TimeProvider time) : IExecutionRunnerFactory
{
    /// <inheritdoc/>
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        parameters is GitLabExecutionParameters gitlab
            ? new GitLabExecutionRunner(gitlab, client, requests, time)
            : throw new InvalidOperationException("GitLab 执行参数类型不匹配。");
}
