using ErrorOr;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>一次执行运行器。运行器只读取执行请求入口与自身执行参数，不读取节点与图。
/// 运行器同时是本次执行的报告来源，报告在执行开始前即可读取。</summary>
public interface IExecutionRunner : IExecutionReportSource
{
    /// <summary>执行一轮，只报成功或失败，成功时给出本次产出。</summary>
    Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken);
}