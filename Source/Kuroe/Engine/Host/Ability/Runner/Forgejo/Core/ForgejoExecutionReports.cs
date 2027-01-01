using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Serialization.Contract;

namespace Kuroe.Host.Ability.Runner.Forgejo;

/// <summary>Forgejo 执行器的身份与报告格式。</summary>
public static class ForgejoExecutionReports
{
    /// <summary>Forgejo 执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.forgejo");

    /// <summary>报告格式名。</summary>
    public const string Format = "forgejo.execution.report.v1";
}

/// <summary>一次 Forgejo 操作留下的报告：阶段、操作、仓库、状态码、耗时与失败说明。</summary>
internal sealed record ForgejoExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Operation,
    string Repository,
    int? StatusCode,
    TimeSpan? Elapsed,
    string? Detail);

/// <summary>Forgejo 执行报告的编解码。</summary>
internal static class ForgejoReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(ForgejoExecutionReportPayload payload) =>
        new(
            ForgejoExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                ForgejoExecutionReportJson.WriteOptions.GetTypeInfo(typeof(ForgejoExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static ForgejoExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(ForgejoExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {ForgejoExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static ForgejoExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != ForgejoExecutionReports.Format)
        {
            throw new FormatException($"不支持的 Forgejo 执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                ForgejoExecutionReportJson.Default.ForgejoExecutionReportPayload)
                ?? throw new FormatException("Forgejo 执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"Forgejo 执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>Forgejo 执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ForgejoExecutionReportPayload))]
internal sealed partial class ForgejoExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}
