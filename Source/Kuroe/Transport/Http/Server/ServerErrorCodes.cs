namespace Kuroe.Transport.Http.Server;

/// <summary>网络接口自身的错误码，不属于代码接口的业务错误码。</summary>
public static class ServerErrorCodes
{
    /// <summary>请求处理中出现未预期异常。</summary>
    public const string Internal = "Server.Internal";
}
