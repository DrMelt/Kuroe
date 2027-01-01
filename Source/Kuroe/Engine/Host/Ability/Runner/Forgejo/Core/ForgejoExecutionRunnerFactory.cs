using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Forgejo;

/// <summary>为 Forgejo 执行建立运行器。</summary>
public sealed class ForgejoExecutionRunnerFactory(
    IForgejoApiClient client,
    TimeProvider time) : IExecutionRunnerFactory
{
    /// <inheritdoc/>
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        parameters is ForgejoExecutionParameters forgejo
            ? new ForgejoExecutionRunner(forgejo, client, requests, time)
            : throw new InvalidOperationException("Forgejo 执行参数类型不匹配。");
}
