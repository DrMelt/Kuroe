using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;

namespace Kuroe.Kernel.Execution.Contract.Request;

/// <summary>一次执行的输入：归属、步骤、执行器身份、执行端口与全部输入取值。
/// 输出校验规则随请求携带，未给出时本次执行没有规则。</summary>
public sealed record ExecutionRequest(
    ExecutionOwnerId Owner,
    ExecutionStepId Step,
    ExecutorIdentity Executor,
    IReadOnlyList<ExecutionInputPort> InputPorts,
    IReadOnlyList<ExecutionInputValue> Inputs,
    IReadOnlyList<ExecutionOutputPort> OutputPorts)
{
    /// <summary>本次执行的输出校验规则表，未给出时没有规则。规则只来自执行请求。</summary>
    public ExecutionRuleTable? Rules { get; init; }

    /// <summary>某个输入端口的文本，多个取值按到达顺序以空行连接。</summary>
    public string? Text(ExecutionPortName port)
    {
        string[] parts =
        [
            .. Inputs
                .Where(input => input.Port == port)
                .Select(input => input.Text)
                .Where(text => text.Length > 0),
        ];

        return parts.Length == 0 ? null : string.Join("\n\n", parts);
    }
}