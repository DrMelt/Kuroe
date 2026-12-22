using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Input;

/// <summary>输入执行器的身份与报告格式。</summary>
public static class InputExecutionReports
{
    /// <summary>输入执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.input");

    /// <summary>报告格式名。</summary>
    internal const string Format = "input.execution.report.v1";
}

/// <summary>一次输入等待留下的报告：阶段、步骤、提问、是否收到回答、回答字符数、等待耗时与失败说明。</summary>
/// <param name="Phase">执行阶段。</param>
/// <param name="Step">等待步骤键。</param>
/// <param name="Question">写给用户的提问，未声明时为空。</param>
/// <param name="Answered">是否收到回答。</param>
/// <param name="AnswerChars">回答字符数。</param>
/// <param name="Waited">本次等待的耗时，尚未结束时为空。</param>
/// <param name="Detail">失败说明，成功时为空。</param>
internal sealed record InputExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Step,
    string? Question,
    bool Answered,
    int AnswerChars,
    TimeSpan? Waited,
    string? Detail);

/// <summary>输入执行报告的编解码。</summary>
internal static class InputReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(InputExecutionReportPayload payload) =>
        new(
            InputExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                InputExecutionReportJson.WriteOptions.GetTypeInfo(typeof(InputExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static InputExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(InputExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {InputExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static InputExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != InputExecutionReports.Format)
        {
            throw new FormatException($"不支持的输入执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                InputExecutionReportJson.Default.InputExecutionReportPayload)
                ?? throw new FormatException("输入执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"输入执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>输入执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(InputExecutionReportPayload))]
internal sealed partial class InputExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}