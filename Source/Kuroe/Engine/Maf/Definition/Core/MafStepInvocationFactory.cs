using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Maf.Definition;

/// <summary>MAF 步骤的执行装配工厂：按步骤标识、模型与本次执行上下文建立执行装配结果。</summary>
public interface IMafStepInvocationFactory
{
    /// <summary>本步骤的执行器身份，装配结果与执行请求都使用它。</summary>
    ExecutorIdentity Executor { get; }

    /// <summary>建立步骤的执行装配结果。装配结果的步骤标识必须与步骤标识一致。</summary>
    ErrorOr<ExecutionInvocation> Create(
        MafNodeId nodeId,
        string model,
        ExecutionParameterContext context);
}

/// <summary>MAF 步骤的执行装配声明：执行器身份、执行运行器工厂与按本次执行上下文构造的参数。</summary>
public sealed record MafStepInvocationFactory(
    ExecutorIdentity Executor,
    IExecutionRunnerFactory Factory,
    Func<ExecutionParameterContext, ErrorOr<IExecutionParameters>> Parameters) : IMafStepInvocationFactory
{
    /// <inheritdoc/>
    public ErrorOr<ExecutionInvocation> Create(
        MafNodeId nodeId,
        string model,
        ExecutionParameterContext context)
    {
        ErrorOr<IExecutionParameters> parameters = Parameters(context with { Model = model });
        if (parameters.IsError)
        {
            return parameters.ErrorsOrEmptyList;
        }

        return new ExecutionInvocation(nodeId.ToExecutionStepId(), Executor, Factory, parameters.Value);
    }
}