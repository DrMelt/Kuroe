namespace Kuroe.Kernel.Execution.Contract.PortContract;

/// <summary>执行输出端口的产出方。</summary>
public enum ExecutionOutputOrigin
{
    /// <summary>由执行契约交回。</summary>
    Contract,

    /// <summary>由执行器直接产出。</summary>
    Executor,
}

/// <summary>执行输出端口：本次执行的结果槽位、产出方、触发承载与契约说明。
/// <see cref="Required"/> 只对 <see cref="ExecutionOutputOrigin.Contract"/> 端口生效。</summary>
public sealed record ExecutionOutputPort(
    ExecutionPortName Name,
    ExecutionPortKind Kind,
    bool Required,
    bool CarriesTrigger,
    string? Description = null)
{
    /// <summary>端口产出方，默认由执行契约交回。</summary>
    public ExecutionOutputOrigin Origin { get; init; } = ExecutionOutputOrigin.Contract;
}
