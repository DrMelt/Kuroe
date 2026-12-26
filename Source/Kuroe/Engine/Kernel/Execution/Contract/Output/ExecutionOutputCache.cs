using System.Collections.Frozen;

using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Execution.Contract.Output;

/// <summary>本次执行已产出的端口值：契约段与执行器段分开保存，按产出方取段与写入。
/// 更新是纯函数，写入返回新的缓存，同一端口由后写入的值覆盖。</summary>
public sealed record ExecutionOutputCache
{
    /// <summary>契约段：由执行契约交回的端口值，键即端口名。</summary>
    public IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> ContractOutputs { get; init; } =
        FrozenDictionary<ExecutionPortName, ExecutionOutputValue>.Empty;

    /// <summary>执行器段：由执行器直接产出的端口值，键即端口名。</summary>
    public IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> ExecutorOutputs { get; init; } =
        FrozenDictionary<ExecutionPortName, ExecutionOutputValue>.Empty;

    /// <summary>没有任何已产出端口的缓存。</summary>
    public static ExecutionOutputCache Empty { get; } = new();

    /// <summary>合并后的统一已产出视图：两段按端口名合到一起，两段同名时取契约段的值。</summary>
    public IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> Produced
    {
        get
        {
            Dictionary<ExecutionPortName, ExecutionOutputValue> produced = [];
            foreach ((ExecutionPortName port, ExecutionOutputValue value) in ExecutorOutputs)
            {
                produced[port] = value;
            }

            foreach ((ExecutionPortName port, ExecutionOutputValue value) in ContractOutputs)
            {
                produced[port] = value;
            }

            return produced;
        }
    }

    /// <summary>按产出方取一段已产出的端口值，键即端口名。</summary>
    public IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> OutputsOf(ExecutionOutputOrigin origin) =>
        origin == ExecutionOutputOrigin.Contract ? ContractOutputs : ExecutorOutputs;

    /// <summary>把端口值写入产出方对应的段，同端口覆盖，返回新的缓存。</summary>
    public ExecutionOutputCache WriteTo(
        ExecutionOutputOrigin origin,
        IReadOnlyList<ExecutionOutputValue> values) =>
        origin == ExecutionOutputOrigin.Contract
            ? this with { ContractOutputs = Overwrite(ContractOutputs, values) }
            : this with { ExecutorOutputs = Overwrite(ExecutorOutputs, values) };

    /// <summary>把端口值写进一段，该段已有端口由本次值覆盖。</summary>
    private static Dictionary<ExecutionPortName, ExecutionOutputValue> Overwrite(
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> section,
        IReadOnlyList<ExecutionOutputValue> values)
    {
        Dictionary<ExecutionPortName, ExecutionOutputValue> written = [];
        foreach ((ExecutionPortName port, ExecutionOutputValue value) in section)
        {
            written[port] = value;
        }

        foreach (ExecutionOutputValue value in values)
        {
            written[value.Port] = value;
        }

        return written;
    }
}