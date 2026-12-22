namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>容器传入端口对成员的转发方式。</summary>
public enum ForwardModeDescription
{
    /// <summary>实例建立时取定文本，成员经 Bindings 读取。</summary>
    Constant,

    /// <summary>保留来源版本与触发位，成员经 From 读取。</summary>
    Signal,
}