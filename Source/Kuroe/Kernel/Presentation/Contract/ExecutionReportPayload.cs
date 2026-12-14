using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行报告负载的读取：核对报告由本执行器给出且格式属于本执行器，再把负载解码为执行器给出的形状。
/// 报告未记录、身份不符、格式不受支持与负载不可读都按格式错误报出，不给出空的解码结果。</summary>
public static class ExecutionReportPayload
{
    /// <summary>按本执行器支持的报告格式读取负载并解码。</summary>
    /// <param name="report">执行器给出的报告。</param>
    /// <param name="executor">读取方负责的执行器身份。</param>
    /// <param name="payload">本执行器的负载形状绑定。</param>
    /// <param name="formats">本执行器支持的报告格式名。</param>
    public static ErrorOr<TPayload> Read<TPayload>(
        ExecutionReport report,
        ExecutorIdentity executor,
        JsonTypeInfo<TPayload> payload,
        params string[] formats)
    {
        if (report.Executor != executor)
        {
            return NotReadable(report, $"报告的执行器 {report.Executor} 与 {executor} 不一致。");
        }

        if (!report.IsRecorded)
        {
            return NotReadable(report, "报告没有记录。");
        }

        if (!formats.Contains(report.Format))
        {
            return NotReadable(report, $"报告格式 {report.Format} 不受支持。");
        }

        try
        {
            if (JsonSerializer.Deserialize(report.Payload, payload) is { } decoded)
            {
                return decoded;
            }
        }
        catch (JsonException exception)
        {
            return NotReadable(report, $"负载无法读取：{exception.Message}");
        }

        return NotReadable(report, "负载为空。");
    }

    private static Error NotReadable(ExecutionReport report, string reason) =>
        Error.Failure(PresentationErrorCodes.Report, $"执行器 {report.Executor} 的表现段无法给出：{reason}");
}