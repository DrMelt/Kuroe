namespace Kuroe.FlowDescription.Definition.Contract.PortContract;

/// <summary>端口类型：名字、语义、未写模式时的默认模式与允许的模式集合。
/// 内置类型由 <see cref="PortTypes"/> 给出，自定义类型经装配前的端口类型注册表登记。</summary>
public readonly record struct PortType
{
    private readonly int _supportedModes;

    private PortType(string name, PortSemantics semantics, PortMode defaultMode, PortMode[] modes)
    {
        Name = name;
        Semantics = semantics;
        DefaultMode = defaultMode;

        int mask = 0;
        foreach (PortMode mode in modes)
        {
            mask |= BitOf(mode);
        }

        _supportedModes = mask;
    }

    /// <summary>类型名，流程文件里的 Type 取值。</summary>
    public string Name { get; }

    /// <summary>端口语义，决定动态产出如何进入目标输入。</summary>
    public PortSemantics Semantics { get; }

    /// <summary>端口未写模式时的默认模式。</summary>
    public PortMode DefaultMode { get; }

    /// <summary>声明一个端口类型，声明默认模式与允许的模式集合。模式集合不能为空，默认模式必须在集合内，语义与模式必须是已定义的枚举值。</summary>
    public static PortType Create(
        string name,
        PortSemantics semantics,
        PortMode defaultMode,
        params PortMode[] modes)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("端口类型名不能为空。", nameof(name));
        }

        if (!Enum.IsDefined(semantics))
        {
            throw new ArgumentException("端口语义不是已定义的取值。", nameof(semantics));
        }

        if (!Enum.IsDefined(defaultMode))
        {
            throw new ArgumentException("端口类型的默认模式不是已定义的取值。", nameof(defaultMode));
        }

        PortMode[] supported = [.. modes.Distinct()];
        if (supported.Length == 0)
        {
            throw new ArgumentException("端口类型必须声明至少一种模式。", nameof(modes));
        }

        if (supported.Any(mode => !Enum.IsDefined(mode)))
        {
            throw new ArgumentException("端口类型声明的模式包含未定义的取值。", nameof(modes));
        }

        if (!supported.Contains(defaultMode))
        {
            throw new ArgumentException("端口类型的默认模式必须在支持模式内。", nameof(defaultMode));
        }

        return new PortType(name, semantics, defaultMode, supported);
    }

    /// <summary>类型是否允许该模式。</summary>
    public bool Supports(PortMode mode) =>
        Enum.IsDefined(mode) && (uint)mode < 32u && (_supportedModes & BitOf(mode)) != 0;

    /// <summary>类型名的文本形式。</summary>
    public override string ToString() => Name;

    private static int BitOf(PortMode mode) => 1 << (int)mode;
}