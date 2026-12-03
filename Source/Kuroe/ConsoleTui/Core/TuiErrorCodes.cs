namespace Kuroe.ConsoleTui;

/// <summary>全屏终端启动期的错误码。</summary>
internal static class TuiErrorCodes
{
    /// <summary>输入或输出被重定向，全屏界面无法读键盘。</summary>
    public const string NotInteractive = "Terminal.NotInteractive";

    /// <summary>启动或收口过程中出现未预期异常。</summary>
    public const string Internal = "Terminal.Internal";
}