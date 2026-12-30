namespace Kuroe.EventGateway;

/// <summary>一次事件入口进程启动的退出码。正常停止为 0，启动、运行或收口失败统一为非零。</summary>
internal static class ExitCodes
{
    /// <summary>正常停止。</summary>
    public const int Success = 0;

    /// <summary>参数、装配、运行或收口失败。</summary>
    public const int Failure = 1;
}
