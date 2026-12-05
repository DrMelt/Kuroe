using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;

namespace Kuroe.Kernel.Execution.Shared.Runtime;

/// <summary>一次执行的请求入口：运行器与工具经它读取请求、交回端口、上报与撤回无法完成、读取契约状态。</summary>
public interface IExecutionRequestEntry
{
    /// <summary>执行标识。</summary>
    ExecutionId Id { get; }

    /// <summary>本次执行的中性请求。</summary>
    ExecutionRequest Request { get; }

    /// <summary>本轮契约状态。</summary>
    ExecutionStatus ReadStatus();

    /// <summary>交回端口产出，已交回的端口由本次值覆盖，成功时给出提交后的本轮契约状态。</summary>
    ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values);

    /// <summary>上报本轮无法完成并给出原因，成功时给出上报后的本轮契约状态。</summary>
    ErrorOr<ExecutionStatus> ReportCannotComplete(string reason);

    /// <summary>撤回本轮的无法完成上报，成功时给出撤回后的本轮契约状态。</summary>
    ErrorOr<ExecutionStatus> WithdrawCannotComplete();
}