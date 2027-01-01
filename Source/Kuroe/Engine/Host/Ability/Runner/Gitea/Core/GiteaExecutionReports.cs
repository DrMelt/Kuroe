using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Serialization.Contract;

namespace Kuroe.Host.Ability.Runner.Gitea;

/// <summary>Gitea 执行器的身份与报告格式。</summary>
public static class GiteaExecutionReports
{
    /// <summary>Gitea 执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.gitea");

    /// <summary>报告格式名。</summary>
    public const string Format = "gitea.execution.report.v1";
}

/// <summary>一次 Gitea 操作留下的报告：阶段、操作、仓库、状态码、耗时与失败说明。</summary>
internal sealed record GiteaExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Operation,
    string Repository,
    int? StatusCode,
    TimeSpan? Elapsed,
    string? Detail);

/// <summary>Gitea 执行报告的编解码。</summary>
internal static class GiteaReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(GiteaExecutionReportPayload payload) =>
        new(
            GiteaExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                GiteaExecutionReportJson.WriteOptions.GetTypeInfo(typeof(GiteaExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static GiteaExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(GiteaExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {GiteaExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static GiteaExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != GiteaExecutionReports.Format)
        {
            throw new FormatException($"不支持的 Gitea 执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                GiteaExecutionReportJson.Default.GiteaExecutionReportPayload)
                ?? throw new FormatException("Gitea 执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"Gitea 执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>Gitea 执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GiteaExecutionReportPayload))]
internal sealed partial class GiteaExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}
