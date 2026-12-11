using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>查看本轮执行契约状态的通道。按执行换一份，查看时才知道是哪个执行在报。</summary>
public sealed class StatusTool(
    IExecutionRequestEntry requests,
    int attempt,
    int maxAttempts)
{
    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } = ContractToolDefinitions.Status()
        .BindData(() => Describe(requests, attempt, maxAttempts));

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
