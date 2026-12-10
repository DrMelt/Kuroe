using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>需交回输出端口的执行节点交回命名端口产出的通道。载体按执行建立，提交时才知道是哪个执行在交。</summary>
/// <remarks>端口清单来自该执行的输出声明，触发条件摘要取自该执行请求携带的规则表。</remarks>
public sealed class PortTool(
    IExecutionRequestEntry requests,
    IReadOnlyList<ExecutionOutputPort>? ports) : ITool
{
    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; } = Declare(requests, ports);

    /// <summary>把契约定义绑上提交该执行端口产出的调用体，有端口清单时写进参数 schema。</summary>
    private static IReadOnlyList<ToolFunction> Declare(
        IExecutionRequestEntry requests,
        IReadOnlyList<ExecutionOutputPort>? ports) =>
    [
        ContractToolDefinitions.Port(ports, Rules(requests, ports))
            .BindData(ContractToolJson.Default.PortInput, input => Submit(requests, ports, input)),
    ];

    /// <summary>本次执行的规则表，没有需交回端口时不读请求。</summary>
    private static ExecutionRuleTable? Rules(IExecutionRequestEntry requests, IReadOnlyList<ExecutionOutputPort>? ports) =>
        ports is { Count: > 0 } ? requests.Request.Rules : null;

    /// <summary>提交端口产出并把提交后的本轮契约状态写成回执，错误原样交回模型。</summary>
    private static ErrorOr<ToolPayload> Submit(
        IExecutionRequestEntry requests,
        IReadOnlyList<ExecutionOutputPort>? ports,
        PortInput input)
    {
        string text = input.ValuesJson.ValueKind == JsonValueKind.String
            ? input.ValuesJson.GetString() ?? string.Empty
            : input.ValuesJson.GetRawText();

        ErrorOr<IReadOnlyList<ExecutionOutputValue>> parsed = PortValues.Parse(text, ports);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        ErrorOr<ExecutionStatus> outcome = requests.SubmitOutputs(parsed.Value);
        if (outcome.IsError)
        {
            return outcome.ErrorsOrEmptyList;
        }

        return ContractToolData.Submit(parsed.Value, outcome.Value);
    }
}
