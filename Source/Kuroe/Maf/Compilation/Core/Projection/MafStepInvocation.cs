using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Compilation.Projection;

/// <summary>执行节点的 MAF 步骤装配：由执行器绑定给出执行器身份、运行器工厂与参数。</summary>
internal sealed class MafStepInvocation(IExecutionBinder binder) : IMafStepInvocationFactory
{
    /// <inheritdoc/>
    public ExecutorIdentity Executor => binder.Executor;

    /// <inheritdoc/>
    public ErrorOr<ExecutionInvocation> Create(
        MafNodeId step,
        string model,
        ExecutionParameterContext context)
    {
        ErrorOr<IExecutionParameters> parameters = binder.Parameters(context with { Model = model });

        return parameters.IsError
            ? parameters.ErrorsOrEmptyList
            : new ExecutionInvocation(step.ToExecutionStepId(), binder.Executor, binder.RunnerFactory, parameters.Value);
    }
}