using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Serialization.Contract;

namespace Kuroe.Host.Ability.Runner.GitLab;

/// <summary>GitLab 执行器的身份与报告格式。</summary>
public static class GitLabExecutionReports
{
    /// <summary>GitLab 执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.gitlab");

    /// <summary>报告格式名。</summary>
    public const string Format = "gitlab.execution.report.v1";
}

/// <summary>一次 GitLab 操作留下的报告：阶段、操作、项目、状态码、耗时与失败说明。</summary>
internal sealed record GitLabExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Operation,
    string Project,
    int? StatusCode,
    TimeSpan? Elapsed,
    string? Detail);

/// <summary>GitLab 执行报告的编解码。</summary>
internal static class GitLabReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(GitLabExecutionReportPayload payload) =>
        new(
            GitLabExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                GitLabExecutionReportJson.WriteOptions.GetTypeInfo(typeof(GitLabExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static GitLabExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(GitLabExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {GitLabExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static GitLabExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != GitLabExecutionReports.Format)
        {
            throw new FormatException($"不支持的 GitLab 执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                GitLabExecutionReportJson.Default.GitLabExecutionReportPayload)
                ?? throw new FormatException("GitLab 执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"GitLab 执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>GitLab 执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GitLabExecutionReportPayload))]
internal sealed partial class GitLabExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}
