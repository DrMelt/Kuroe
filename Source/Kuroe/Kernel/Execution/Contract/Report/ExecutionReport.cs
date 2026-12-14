using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Execution.Contract.Report;

/// <summary>一次执行的执行器报告：给出报告的执行器身份、报告格式与执行器实现编码的负载。
/// 报告由执行器给出，执行核只保存与转交，不解释负载。</summary>
public sealed record ExecutionReport(
    ExecutorIdentity Executor,
    string Format,
    string Payload)
{
    /// <summary>尚未记录报告的格式名。执行器未给出报告，或重建的存档没有报告时使用，负载为空。</summary>
    public const string NotRecordedFormat = "execution.report.not-recorded.v1";

    /// <summary>本次报告是否由执行器给出并记录了负载。</summary>
    public bool IsRecorded => Format != NotRecordedFormat;

    /// <summary>重建一个尚未记录报告的执行器报告。</summary>
    public static ExecutionReport NotRecorded(ExecutorIdentity executor) =>
        new(executor, NotRecordedFormat, string.Empty);
}