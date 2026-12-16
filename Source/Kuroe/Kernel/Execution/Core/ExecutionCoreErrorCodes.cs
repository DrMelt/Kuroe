namespace Kuroe.Kernel.Execution;

/// <summary>执行核在契约写入口上拒绝非法动作时给出的错误码。</summary>
internal static class ExecutionCoreErrorCodes
{
    /// <summary>只有进行中的执行能提交端口产出、上报或撤回无法完成。</summary>
    public const string ToolArgument = "Tool.Argument";

    /// <summary>模型请求超时，执行未收口。</summary>
    public const string Timeout = "Execution.Timeout";

    /// <summary>执行运行器抛出未预期异常。</summary>
    public const string Failure = "Execution.Failure";
}
