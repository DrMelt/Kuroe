namespace Kuroe.Console;

/// <summary>全屏终端启动期的错误码。</summary>
internal static class TuiErrorCodes
{
    /// <summary>输入或输出被重定向，全屏界面无法读键盘。</summary>
    public const string NotInteractive = "Terminal.NotInteractive";

    /// <summary>给定的远程服务端地址不是合法的 HTTP 或 HTTPS 绝对地址。</summary>
    public const string InvalidRemote = "Terminal.InvalidRemote";

    /// <summary>启动或收口过程中出现未预期异常。</summary>
    public const string Internal = "Terminal.Internal";
}
