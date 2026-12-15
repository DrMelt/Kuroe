using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>撤回无法完成上报的通道。按执行换一份，撤回时才知道是哪个执行在撤。</summary>
public sealed class WithdrawCannotCompleteTool(IExecutionRequestEntry requests)
{
    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } = ToolFunction.Bind(
        ContractToolDefinitions.WithdrawCannotComplete(),
        () => Withdraw(requests));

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
