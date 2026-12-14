using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>一次执行的装配：步骤标识、执行器身份、运行器工厂与类型专属参数。</summary>
public sealed record ExecutionInvocation(
    ExecutionStepId Step,
    ExecutorIdentity Executor,
    IExecutionRunnerFactory Factory,
    IExecutionParameters Parameters);