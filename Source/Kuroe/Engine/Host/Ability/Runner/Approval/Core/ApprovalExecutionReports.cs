using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Approval;

/// <summary>审批执行器的身份与报告格式。</summary>
public static class ApprovalExecutionReports
{
    /// <summary>审批执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.approval");

    /// <summary>报告格式名。</summary>
    internal const string Format = "approval.execution.report.v1";
}

/// <summary>一次审批等待留下的报告：阶段、步骤、提问、是否批准、产出端口数、等待耗时与失败说明。</summary>
/// <param name="Phase">执行阶段。</param>
/// <param name="Step">等待步骤键。</param>
/// <param name="Question">写给用户的批准请求，未声明时为空。</param>
/// <param name="Approved">是否收到批准。</param>
/// <param name="OutputPorts">本次交回的执行器端口数。</param>
/// <param name="Waited">本次等待的耗时，尚未结束时为空。</param>
/// <param name="Detail">失败说明，成功时为空。</param>
internal sealed record ApprovalExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Step,
    string? Question,
    bool Approved,
    int OutputPorts,
    TimeSpan? Waited,
    string? Detail);

/// <summary>审批执行报告的编解码。</summary>
internal static class ApprovalReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(ApprovalExecutionReportPayload payload) =>
        new(
            ApprovalExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                ApprovalExecutionReportJson.WriteOptions.GetTypeInfo(typeof(ApprovalExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static ApprovalExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(ApprovalExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {ApprovalExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static ApprovalExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != ApprovalExecutionReports.Format)
        {
            throw new FormatException($"不支持的审批执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                ApprovalExecutionReportJson.Default.ApprovalExecutionReportPayload)
                ?? throw new FormatException("审批执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"审批执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>审批执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ApprovalExecutionReportPayload))]
internal sealed partial class ApprovalExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}