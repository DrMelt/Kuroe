namespace Kuroe.Kernel.Execution.Contract.PortContract;

/// <summary>执行输入端口：本次执行接受的输入通道、默认文本与说明。</summary>
public sealed record ExecutionInputPort(
    ExecutionPortName Name,
    ExecutionPortKind Kind,
    bool Required,
    string? DefaultText,
    string? Description = null);