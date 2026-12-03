namespace Kuroe.ConsoleTui;

/// <summary>终端能力判断：全屏界面要求能读键盘。</summary>
internal static class InteractiveTerminal
{
    /// <summary>输入与输出都没有被重定向时才能进入全屏界面。</summary>
    internal static bool IsAvailable(bool inputRedirected, bool outputRedirected) =>
        !inputRedirected && !outputRedirected;
}