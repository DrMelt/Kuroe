using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>查看本轮执行契约状态的通道。载体按执行换一份，查看时才知道是哪个执行在报。</summary>
/// <remarks>按执行建立载体。</remarks>
public sealed class StatusTool(
    IExecutionRequestEntry requests,
    int attempt,
    int maxAttempts) : ITool
{
    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; } = Declare(requests, attempt, maxAttempts);

    /// <summary>把状态定义绑上读取该执行契约状态的调用体。</summary>
    private static IReadOnlyList<ToolFunction> Declare(
        IExecutionRequestEntry requests,
        int attempt,
        int maxAttempts) =>
    [
        ContractToolDefinitions.Status().BindData(() => Describe(requests, attempt, maxAttempts)),
    ];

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
