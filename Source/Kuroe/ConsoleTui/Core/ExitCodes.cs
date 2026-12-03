namespace Kuroe.ConsoleTui;

/// <summary>一次全屏终端启动的退出码。成功进入界面并正常退出为 0，任一启动或收口失败统一为非零。</summary>
internal static class ExitCodes
{
    /// <summary>界面正常退出。</summary>
    public const int Success = 0;

    /// <summary>参数、装配、界面或收口失败。</summary>
    public const int Failure = 1;
}