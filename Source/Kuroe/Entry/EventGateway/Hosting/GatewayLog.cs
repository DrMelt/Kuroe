namespace Kuroe.EventGateway.Hosting;

/// <summary>事件入口的日志消息，按源生成委托记录。</summary>
internal static partial class GatewayLog
{
    /// <summary>请求处理中出现未预期异常。</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "请求处理失败。")]
    public static partial void RequestFailed(ILogger logger, Exception exception);

    /// <summary>读取收件箱失败。</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "读取事件收件箱失败：{Description}")]
    public static partial void InboxReadFailed(ILogger logger, string description);

    /// <summary>处理回执失败。</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "处理事件 {Source}/{Delivery} 失败：{Description}")]
    public static partial void ProcessedFailed(ILogger logger, string source, string delivery, string description);

    /// <summary>后台循环出现未预期异常。</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "事件工作循环失败。")]
    public static partial void LoopFailed(ILogger logger, Exception exception);
}
