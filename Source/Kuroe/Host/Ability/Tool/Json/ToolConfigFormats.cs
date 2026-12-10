namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>工具配置格式的注册表：格式标识到实现的唯一入口。注册在装配前完成，之后只读。注册必须显式，不做程序集扫描。</summary>
public sealed class ToolConfigFormats
{
    private readonly Dictionary<string, IToolConfigFormat> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IToolConfigFormat> _ordered = [];

    /// <summary>注册一个配置格式，同标识覆盖。同标识注册在原位替换，次序不变。</summary>
    public void Register(IToolConfigFormat format)
    {
        if (_byId.TryGetValue(format.Id, out IToolConfigFormat? existing))
        {
            _ordered[_ordered.IndexOf(existing)] = format;
        }
        else
        {
            _ordered.Add(format);
        }

        _byId[format.Id] = format;
    }

    /// <summary>已注册的配置格式，按注册序。</summary>
    public IReadOnlyList<IToolConfigFormat> Formats => _ordered;

    /// <summary>按格式标识取实现，未注册时为空。</summary>
    public IToolConfigFormat? Find(string formatId) =>
        _byId.TryGetValue(formatId, out IToolConfigFormat? format) ? format : null;
}