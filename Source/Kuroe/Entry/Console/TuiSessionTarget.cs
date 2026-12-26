namespace Kuroe.Console;

/// <summary>一次全屏界面要切换到的目标：本地工作目录没有服务器后端，或连接远程服务端。</summary>
internal abstract record TuiSessionTarget
{
    /// <summary>本地工作目录目标；目录为空时沿用工作目录解析的默认规则。</summary>
    /// <param name="WorkDirectory">工作目录。</param>
    public sealed record LocalWorkspace(string? WorkDirectory) : TuiSessionTarget;

    /// <summary>远程服务端目标。</summary>
    /// <param name="RemoteUrl">远程服务端地址。</param>
    public sealed record Server(string RemoteUrl) : TuiSessionTarget;
}

/// <summary>界面请求的会话动作：切换当前界面目标，或关闭一个本地会话。</summary>
internal abstract record TuiShellRequest
{
    /// <summary>切换到指定目标：本地工作目录或远程服务端。</summary>
    /// <param name="Target">目标会话。</param>
    public sealed record Switch(TuiSessionTarget Target) : TuiShellRequest;

    /// <summary>关闭指定工作目录的本地会话；关闭当前会话时由启动器决定下一个目标。</summary>
    /// <param name="WorkingDirectory">要关闭的本地工作目录。</param>
    public sealed record CloseLocal(string WorkingDirectory) : TuiShellRequest;
}
