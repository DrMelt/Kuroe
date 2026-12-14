using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

namespace Kuroe.Flow.TestSupport;

/// <summary>测试用的图节点能力：测试执行节点只提供空参数与不建立运行器的工厂。</summary>
public static class TestNodeCapabilities
{
    /// <summary>建出测试能力映射。</summary>
    public static GraphNodeCapabilities Build()
    {
        GraphNodeCapabilities capabilities = new();
        capabilities.Register(
            TestNodeTypes.ExecutableKind,
            _ => new ExecutionBinder(
                Executor,
                new UnusedRunnerFactory(),
                _ => EmptyExecutionParameters.Instance));

        return capabilities;
    }

    /// <summary>测试执行节点的执行器身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("flow.test.executable");

    private sealed class UnusedRunnerFactory : IExecutionRunnerFactory
    {
        public IExecutionRunner Create(
            IExecutionParameters parameters,
            IExecutionRequestEntry requests) =>
            throw new InvalidOperationException("测试节点类型不建立运行器。");
    }
}
