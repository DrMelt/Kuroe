namespace Kuroe.FlowDescription.Definition.Contract.PortContract;

/// <summary>内置端口类型：文本、上下文与触发信号，各自声明默认模式与允许的模式集合，模式不再生成类型名后缀。
/// 自定义类型经装配前的端口类型注册表登记，解析不区分大小写。</summary>
public static class PortTypes
{
    /// <summary>文本端口。</summary>
    public static PortType Text { get; } = PortType.Create(
        "Text",
        PortSemantics.Text,
        PortMode.Plain,
        PortMode.Plain,
        PortMode.Trigger,
        PortMode.Constant);

    /// <summary>上下文端口。</summary>
    public static PortType Context { get; } = PortType.Create(
        "Context",
        PortSemantics.Context,
        PortMode.Plain,
        PortMode.Plain,
        PortMode.Constant);

    /// <summary>触发信号端口。</summary>
    public static PortType Signal { get; } = PortType.Create(
        "Signal",
        PortSemantics.Signal,
        PortMode.Plain,
        PortMode.Plain,
        PortMode.Trigger,
        PortMode.Constant);
}
