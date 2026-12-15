using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>查看本轮执行契约状态的通道。按执行换一份，查看时才知道是哪个执行在报。</summary>
public sealed class StatusTool(
    IExecutionRequestEntry requests,
    int attempt,
    int maxAttempts)
{
    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } = ToolFunction.Bind(
        ContractToolDefinitions.Status(),
        () => Describe(requests, attempt, maxAttempts));

    /// <summary>本轮契约状态的结构化数据。</summary>
    private static ErrorOr<ToolPayload> Describe(
        IExecutionRequestEntry requests,
        int attempt,
        int maxAttempts)
    {
        ExecutionStatus status = requests.ReadStatus();

        return ContractToolData.Status(status, attempt, maxAttempts);
    }
}
