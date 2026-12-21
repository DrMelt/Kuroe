using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行报告负载的读取：核对执行器身份一致且格式属于本执行器，再把负载解码为执行器给出的形状。
/// 报告未记录、身份不符、格式不受支持与负载不可读都按格式错误报出，不给出空的解码结果。</summary>
public static class ExecutionReportPayload
{
    /// <summary>按本执行器支持的报告格式读取负载并解码。</summary>
    /// <param name="snapshot">执行快照，报告取自其执行数据。</param>
    /// <param name="executor">读取方负责的执行器身份。</param>
    /// <param name="payload">本执行器的负载形状绑定。</param>
    /// <param name="formats">本执行器支持的报告格式名。</param>
    public static ErrorOr<TPayload> Read<TPayload>(
        ExecutionSnapshot snapshot,
        ExecutorIdentity executor,
        JsonTypeInfo<TPayload> payload,
        params string[] formats)
    {
        if (snapshot.Request.Executor != executor)
        {
            return NotReadable(executor, $"快照的执行器 {snapshot.Request.Executor} 与 {executor} 不一致。");
        }

        if (snapshot.Data.Report is not { } report)
        {
            return NotReadable(executor, "报告没有记录。");
        }

        if (report.Format == ExecutionData.NotRecordedReportFormat)
        {
            return NotReadable(executor, "报告没有记录。");
        }

        if (!formats.Contains(report.Format))
        {
            return NotReadable(executor, $"报告格式 {report.Format} 不受支持。");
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
            return NotReadable(executor, $"负载无法读取：{exception.Message}");
        }

        return NotReadable(executor, "负载为空。");
    }

    private static Error NotReadable(ExecutorIdentity executor, string reason) =>
        Error.Failure(PresentationErrorCodes.Report, $"执行器 {executor} 的表现段无法给出：{reason}");
}