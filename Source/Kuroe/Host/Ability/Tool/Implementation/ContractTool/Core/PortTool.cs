using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>需交回输出端口的执行节点交回命名端口产出的通道。按执行建立，提交时才知道是哪个执行在交。</summary>
/// <remarks>端口清单来自该执行的输出声明，触发条件摘要取自该执行请求携带的规则表。</remarks>
public sealed class PortTool(
    IExecutionRequestEntry requests,
    IReadOnlyList<ExecutionOutputPort>? ports)
{
    /// <summary>本工具的函数，有端口清单时写进参数 schema。</summary>
    public ToolFunction Function { get; } = ToolFunction.Bind(
        ContractToolDefinitions.Port(ports, Rules(requests, ports)),
        ContractToolJson.Default.PortInput,
        input => Submit(requests, ports, input));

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
