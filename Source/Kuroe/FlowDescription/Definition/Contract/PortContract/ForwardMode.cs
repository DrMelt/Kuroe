namespace Kuroe.FlowDescription.Definition.Contract.PortContract;

/// <summary>容器传入端口对成员的转发方式：实例内常量或按版本的信号。</summary>
public enum ForwardMode
{
    /// <summary>实例建立时取定文本，成员经 <c>Bindings</c> 读取，不参与版本与门控。</summary>
    Constant,

    /// <summary>保留来源版本与触发位，成员经 <c>From</c> 读取，参与启动组与门控。</summary>
    Signal,
}