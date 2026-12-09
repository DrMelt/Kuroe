using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>参数的值形态：写出 schema、读取实参、判断出现与提供默认值。</summary>
public abstract record ToolParameterShape
{
    /// <summary>写出参数的属性 schema。</summary>
    public abstract void WriteSchema(Utf8JsonWriter writer, string description);

    /// <summary>这次调用是否取到可用值。</summary>
    public abstract bool HasValue(ToolName name, ToolArguments arguments);

    /// <summary>这次调用是否出现实参。</summary>
    public abstract bool IsPresent(ToolName name, ToolArguments arguments);

    /// <summary>参数未给出时的值，没有默认值时为空。</summary>
    public virtual bool TryGetDefault(out object? value)
    {
        value = null;

        return false;
    }
}