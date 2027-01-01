using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Gitea;

/// <summary>为 Gitea 执行建立运行器。</summary>
public sealed class GiteaExecutionRunnerFactory(
    IGiteaApiClient client,
    TimeProvider time) : IExecutionRunnerFactory
{
    /// <inheritdoc/>
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        parameters is GiteaExecutionParameters gitea
            ? new GiteaExecutionRunner(gitea, client, requests, time)
            : throw new InvalidOperationException("Gitea 执行参数类型不匹配。");
}
