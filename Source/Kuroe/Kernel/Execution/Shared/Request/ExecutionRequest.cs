using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;

namespace Kuroe.Kernel.Execution.Shared.Request;

/// <summary>一次执行的输入：归属、步骤、执行器身份、执行端口与全部输入取值。</summary>
public sealed record ExecutionRequest(
    ExecutionOwnerId Owner,
    ExecutionStepId Step,
    ExecutorIdentity Executor,
    IReadOnlyList<ExecutionInputPort> InputPorts,
    IReadOnlyList<ExecutionInputValue> Inputs,
    IReadOnlyList<ExecutionOutputPort> OutputPorts)
{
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