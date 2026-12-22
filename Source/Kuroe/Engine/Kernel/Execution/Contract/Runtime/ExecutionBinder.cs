using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>执行器绑定的通用实现：固定执行器身份与运行器工厂，参数由给定构造给出。</summary>
public sealed class ExecutionBinder(
    ExecutorIdentity executor,
    IExecutionRunnerFactory runnerFactory,
    Func<ExecutionParameterContext, ErrorOr<IExecutionParameters>> parameters) : IExecutionBinder
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor { get; } = executor;

    /// <inheritdoc/>
    public IExecutionRunnerFactory RunnerFactory { get; } = runnerFactory;

    /// <inheritdoc/>
    public ErrorOr<IExecutionParameters> Parameters(ExecutionParameterContext context) => parameters(context);
}