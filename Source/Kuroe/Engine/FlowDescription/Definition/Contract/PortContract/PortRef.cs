using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Definition.Contract.PortContract;

/// <summary>端口引用：来源标签与端口名。来源为空且是绑定端口时由所在容器的绑定域展开，
/// 开始端口引用直接落到流程端口，边界引用落到所属容器的传入端口。类型不随引用走，由来源端口表在编译期解析。</summary>
public readonly record struct PortRef
{
    private PortRef(NodeLabel? source, PortName port, bool isStart, bool isBoundary)
    {
        Source = source;
        Port = port;
        IsStart = isStart;
        IsBoundary = isBoundary;
    }

    /// <summary>来源标签，绑定端口、开始端口与边界端口为空。</summary>
    public NodeLabel? Source { get; }

    /// <summary>端口名。</summary>
    public PortName Port { get; }

    /// <summary>是否为流程开始端口引用。</summary>
    public bool IsStart { get; }

    /// <summary>是否为所属容器的传入端口引用。</summary>
    public bool IsBoundary { get; }

    /// <summary>绑定端口引用：容器成员经 @端口 取传入端口。</summary>
    public static PortRef Bound(PortName port) => new(null, port, isStart: false, isBoundary: false);

    /// <summary>容器传入端口引用：在所属容器作用域取转发端口。</summary>
    public static PortRef Container(PortName port) => new(null, port, isStart: false, isBoundary: true);

    /// <summary>流程开始端口引用：根作用域的 @端口。</summary>
    public static PortRef Start(PortName port) => new(null, port, isStart: true, isBoundary: false);

    /// <summary>命名端口的引用：来源@端口。</summary>
    public static PortRef Named(NodeLabel source, PortName port) => new(source, port, isStart: false, isBoundary: false);

    /// <summary>引用文本：开始端口、绑定端口与边界端口都写 @端口，其余写 来源@端口。</summary>
    public string Display => Source is { } source ? $"{source}@{Port.Value}" : $"@{Port.Value}";
}
