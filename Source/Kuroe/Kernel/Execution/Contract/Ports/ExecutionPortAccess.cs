using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract.Ports;

/// <summary>按执行请求给出的端口访问。</summary>
public sealed class ExecutionPortAccess(ExecutionRequest request) : IExecutionPortAccess
{
    /// <inheritdoc/>
    public IReadOnlyList<ExecutionOutputPort> Outputs => request.OutputPorts;

    /// <inheritdoc/>
    public string? Text(ExecutionPortName port) => request.Text(port);
}