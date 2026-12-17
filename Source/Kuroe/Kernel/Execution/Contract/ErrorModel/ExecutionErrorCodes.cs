namespace Kuroe.Kernel.Execution.Contract.ErrorModel;

/// <summary>执行契约的错误码。</summary>
public static class ExecutionErrorCodes
{
    /// <summary>执行号不存在。</summary>
    public const string NotFound = "Execution.NotFound";

    /// <summary>执行端口名不合法。</summary>
    public const string Port = "ExecutionPort";

    /// <summary>执行契约不合法。</summary>
    public const string Contract = "ExecutionContract";

    /// <summary>执行规则不成立。</summary>
    public const string RuleFailed = "ExecutionRuleFailed";

    /// <summary>执行输出不完整：规则引用的端口尚未产出。</summary>
    public const string OutputIncomplete = "ExecutionOutputIncomplete";

    /// <summary>执行未附加记录写入口。</summary>
    public const string Records = "Execution.Records";

    /// <summary>该执行已结束。</summary>
    public const string Settled = "Execution.Settled";

    /// <summary>该执行尚未启动。</summary>
    public const string NotStarted = "Execution.NotStarted";

    /// <summary>执行派发异常。</summary>
    public const string Dispatch = "Execution.Dispatch";

    /// <summary>执行被中断。</summary>
    public const string Interrupted = "Execution.Interrupted";

    /// <summary>执行未收口。</summary>
    public const string Uncollected = "Execution.Uncollected";

    /// <summary>模型报告无法完成。</summary>
    public const string CannotComplete = "Execution.CannotComplete";
}