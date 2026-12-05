using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Errors;

namespace Kuroe.Kernel.Execution.Shared.Contract;

/// <summary>本轮无法完成的上报：原因在建立时去掉首尾空白且不能为空白。</summary>
public readonly record struct CannotCompleteReport
{
    /// <summary>按原因建立上报，拒绝空白原因。</summary>
    public CannotCompleteReport(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("无法完成原因不能为空白。", nameof(reason));
        }

        Reason = reason.Trim();
    }

    /// <summary>上报原因。</summary>
    public string Reason { get; }

    /// <summary>按原因建立上报，原因为空白时返回校验错误。</summary>
    public static ErrorOr<CannotCompleteReport> Create(string reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? [Error.Validation(ExecutionErrorCodes.Contract, "无法完成原因不能为空白。")]
            : new CannotCompleteReport(reason);

    /// <summary>原因文本。</summary>
    public override string ToString() => Reason;
}