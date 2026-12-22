using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>上报本轮无法完成的通道。按执行换一份，上报时才知道是哪个执行在报。</summary>
public sealed class CannotCompleteTool(IExecutionRequestEntry requests)
{
    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } = ToolFunction.Bind(
        ContractToolDefinitions.CannotComplete(),
        ContractToolJson.Default.CannotCompleteInput,
        input => Report(requests, input));

    /// <summary>上报本轮无法完成并把上报后的本轮契约状态写成回执，错误原样交回模型。</summary>
    private static ErrorOr<ToolPayload> Report(
        IExecutionRequestEntry requests,
        CannotCompleteInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Reason))
        {
            return ToolErrors.Argument("上报无法完成时必须给出原因。");
        }

        ErrorOr<ExecutionStatus> outcome = requests.ReportCannotComplete(input.Reason);
        if (outcome.IsError)
        {
            return outcome.ErrorsOrEmptyList;
        }

        return ContractToolData.Report(outcome.Value);
    }
}
