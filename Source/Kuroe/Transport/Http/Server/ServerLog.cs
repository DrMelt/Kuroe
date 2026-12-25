namespace Kuroe.Transport.Http.Server;

/// <summary>网络接口的日志消息，请求处理出现未预期异常时按源生成委托记录。</summary>
internal static partial class ServerLog
{
    /// <summary>请求处理中出现未预期异常。</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "请求处理失败。")]
    public static partial void RequestFailed(ILogger logger, Exception exception);

    /// <summary>内容上传下载的临时目录清理失败。</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "临时目录清理失败：{Path}。")]
    public static partial void TempCleanupFailed(ILogger logger, string path, Exception exception);
}
