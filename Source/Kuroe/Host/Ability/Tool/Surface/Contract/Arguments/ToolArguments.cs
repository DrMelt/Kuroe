using System.Text.Json;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Arguments;

/// <summary>一次工具调用的原始实参，只在工具契约的调用边界使用。</summary>
public sealed class ToolCallArguments
{
    private readonly IReadOnlyDictionary<string, object?> _values;

    /// <summary>用原始实参构造。</summary>
    public ToolCallArguments(IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
    }

    /// <summary>原始实参。</summary>
    internal IReadOnlyDictionary<string, object?> Values => _values;

    /// <summary>某个名字是否给出可用值。缺失、null 与 undefined 都算未给出。</summary>
    internal bool Has(string name) =>
        _values.TryGetValue(name, out object? value) && IsPresent(value);

    /// <summary>取某个名字的原始值，未给出时为空。</summary>
    internal bool TryGet(string name, out object? value)
    {
        if (_values.TryGetValue(name, out value) && IsPresent(value))
        {
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>原始值是否给出。</summary>
    internal static bool IsPresent(object? value) =>
        value is not null and not JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined };
}
