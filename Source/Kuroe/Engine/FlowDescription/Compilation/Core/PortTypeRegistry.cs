
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Definition.Contract.PortContract;

namespace Kuroe.FlowDescription.Compilation;

/// <summary>端口类型注册表的默认实现：预置内置端口类型，按名字登记与解析，名字不区分大小写。同名类型不能重复注册。</summary>
public sealed class PortTypeRegistry : IPortTypeRegistry
{
    private readonly Dictionary<string, PortType> _byName = new(StringComparer.OrdinalIgnoreCase)
    {
        [PortTypes.Text.Name] = PortTypes.Text,
        [PortTypes.Context.Name] = PortTypes.Context,
        [PortTypes.Signal.Name] = PortTypes.Signal,
    };

    /// <inheritdoc/>
    public PortType Register(
        string name,
        PortSemantics semantics,
        PortMode defaultMode,
        params PortMode[] modes)
    {
        PortType type = PortType.Create(name, semantics, defaultMode, modes);
        if (!_byName.TryAdd(name, type))
        {
            throw new InvalidOperationException($"端口类型 {name} 重复注册。");
        }

        return type;
    }

    /// <inheritdoc/>
    public bool TryParse(string? name, out PortType type)
    {
        if (name is not null && _byName.TryGetValue(name, out PortType found))
        {
            type = found;

            return true;
        }

        type = default;

        return false;
    }
}
