using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Execution.Contract.Request;

/// <summary>流程控制建立执行装配时交给执行参数构造的输入。</summary>
public sealed record ExecutionParameterContext(
    ExecutionOwnerId Owner,
    ExecutionStepId Step,
    int Attempt,
    int MaxAttempts,
    IReadOnlyList<ExecutionInputPort> InputPorts,
    IReadOnlyList<ExecutionInputValue> Inputs,
    IReadOnlyList<ExecutionOutputPort> OutputPorts,
    string? Model)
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