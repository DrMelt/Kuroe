using ErrorOr;

namespace Kuroe.Transport.Contract;

/// <summary>传输连接状态。</summary>
public enum TransportConnectionState
{
    /// <summary>未连接。</summary>
    Disconnected,

    /// <summary>连接中。</summary>
    Connecting,

    /// <summary>已连接。</summary>
    Connected,

    /// <summary>连接中断，正在重连。</summary>
    Reconnecting,
}

/// <summary>传输连接状态变化。</summary>
public sealed record TransportConnectionChange(TransportConnectionState State, string? Message = null);

/// <summary>一次传输请求：操作名、正文与可选内容字节。路由与序列化由具体传输与协议负责。</summary>
public sealed record TransportRequest(
    string Operation,
    string? Body = null,
    byte[]? Content = null);

/// <summary>一次传输应答：是否成功、协议正文与可选内容字节。非成功应答的正文可能携带协议错误体。</summary>
public sealed record TransportReply(bool Succeeded, string Body, byte[]? Content = null);

/// <summary>事件流中的一条事件：事件名、JSON 正文与可选序号。</summary>
public sealed record TransportEvent(string Name, string Data, long? Sequence = null);

/// <summary>传输事件流：按到达顺序读取事件，取消即结束。</summary>
public interface ITransportEventFeed : IAsyncDisposable
{
    /// <summary>读取事件。</summary>
    IAsyncEnumerable<TransportEvent> ReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>传输抽象：负责请求交换、事件流与连接生命周期，不理解业务与页面。</summary>
public interface ITransport : IAsyncDisposable
{
    /// <summary>当前连接状态。</summary>
    TransportConnectionState Connection { get; }

    /// <summary>连接状态变化。</summary>
    event Action<TransportConnectionChange>? ConnectionChanged;

    /// <summary>发送一次请求并读取应答。</summary>
    Task<ErrorOr<TransportReply>> SendAsync(TransportRequest request, CancellationToken cancellationToken = default);

    /// <summary>打开事件流；实现内部负责断线重连与连接状态更新。</summary>
    Task<ErrorOr<ITransportEventFeed>> OpenEventsAsync(CancellationToken cancellationToken = default);
}

/// <summary>传输层错误。</summary>
public static class TransportErrorCodes
{
    /// <summary>连接失败。</summary>
    public const string Connection = "Transport.Connection";
    /// <summary>连接超时。</summary>
    public const string Timeout = "Transport.Timeout";
    /// <summary>请求被取消。</summary>
    public const string Canceled = "Transport.Canceled";
    /// <summary>事件流中断且无法恢复。</summary>
    public const string Stream = "Transport.Stream";
    /// <summary>应答正文无法解析。</summary>
    public const string Format = "Transport.Format";
    /// <summary>请求路径不合法。</summary>
    public const string Invalid = "Transport.Invalid";
}
