using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行器的身份与报告格式。</summary>
public static class LlmExecutionReports
{
    /// <summary>Llm 执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.llm");

    /// <summary>报告格式名。</summary>
    internal const string Format = "llm.execution.report.v1";
}

/// <summary>一次 Llm 执行留下的报告：阶段、模型、工具数量、系统指令有无、
/// 契约输出端口与仍未交回的端口、恢复载荷痕迹与失败说明。用量在 Llm 执行数据载荷中。</summary>
/// <param name="Phase">执行阶段。</param>
/// <param name="Model">本次执行使用的模型，未声明时为空。</param>
/// <param name="Tools">本次执行可用的工具数量。</param>
/// <param name="HasSystemPrompt">本次执行是否带系统指令。</param>
/// <param name="ContractPorts">本轮契约要求的输出端口名。</param>
/// <param name="OutstandingPorts">仍未交回的契约输出端口名。</param>
/// <param name="Resumable">是否留下可继续的恢复载荷。</param>
/// <param name="Detail">失败说明，成功时为空。</param>
internal sealed record LlmExecutionReportPayload(
    ExecutionReportPhase Phase,
    string? Model,
    int Tools,
    bool HasSystemPrompt,
    IReadOnlyList<string> ContractPorts,
    IReadOnlyList<string> OutstandingPorts,
    bool Resumable,
    string? Detail);

/// <summary>Llm 执行报告的编解码。</summary>
internal static class LlmExecutionReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(LlmExecutionReportPayload payload) =>
        new(
            LlmExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                LlmExecutionReportJson.WriteOptions.GetTypeInfo(typeof(LlmExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static LlmExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(LlmExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {LlmExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static LlmExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != LlmExecutionReports.Format)
        {
            throw new FormatException($"不支持的 Llm 执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                LlmExecutionReportJson.Default.LlmExecutionReportPayload)
                ?? throw new FormatException("Llm 执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"Llm 执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>Llm 执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(LlmExecutionReportPayload))]
internal sealed partial class LlmExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}