using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.GitHub;

/// <summary>为 GitHub 执行建立运行器。</summary>
public sealed class GitHubExecutionRunnerFactory(
    IGitHubApiClient client,
    TimeProvider time) : IExecutionRunnerFactory
{
    /// <inheritdoc/>
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        parameters is GitHubExecutionParameters github
            ? new GitHubExecutionRunner(github, client, requests, time)
            : throw new InvalidOperationException("GitHub 执行参数类型不匹配。");
}
