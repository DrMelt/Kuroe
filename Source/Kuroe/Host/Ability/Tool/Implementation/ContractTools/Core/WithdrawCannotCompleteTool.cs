using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>撤回无法完成上报的通道。载体按执行换一份，撤回时才知道是哪个执行在撤。</summary>
/// <remarks>按执行建立载体。</remarks>
public sealed class WithdrawCannotCompleteTool(IExecutionRequestEntry requests) : ITool
{
    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; } = Declare(requests);

    /// <summary>把契约定义绑上撤回该执行无法完成上报的调用体。</summary>
    private static IReadOnlyList<ToolFunction> Declare(IExecutionRequestEntry requests) =>
    [
        ContractToolDefinitions.WithdrawCannotComplete().BindData(() => Withdraw(requests)),
    ];

    /// <summary>撤回无法完成上报并把撤回后的本轮契约状态写成回执，错误原样交回模型。</summary>
    private static ErrorOr<ToolPayload> Withdraw(IExecutionRequestEntry requests)
    {
        ErrorOr<ExecutionStatus> outcome = requests.WithdrawCannotComplete();
        if (outcome.IsError)
        {
            return outcome.ErrorsOrEmptyList;
        }

        return ContractToolData.Withdraw(outcome.Value);
    }
}
