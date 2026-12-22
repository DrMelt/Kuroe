namespace Kuroe.Kernel.Execution.Contract.PortContract;

/// <summary>一次执行在一个输出端口上交回的值。触发位表达是否驱动下游。</summary>
public sealed record ExecutionOutputValue(
    ExecutionPortName Port,
    string? Text,
    bool Fires = true)
{
    /// <summary>端口的多段内容。Context 端口用它保留来源。</summary>
    public IReadOnlyList<ExecutionValuePart> Parts { get; init; } = [];
}
