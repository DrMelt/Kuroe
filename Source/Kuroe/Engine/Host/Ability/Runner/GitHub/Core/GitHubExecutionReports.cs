using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Serialization.Contract;

namespace Kuroe.Host.Ability.Runner.GitHub;

/// <summary>GitHub 执行器的身份与报告格式。</summary>
public static class GitHubExecutionReports
{
    /// <summary>GitHub 执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.github");

    /// <summary>报告格式名。</summary>
    public const string Format = "github.execution.report.v1";
}

/// <summary>一次 GitHub 操作留下的报告：阶段、操作、仓库、状态码、耗时与失败说明。</summary>
internal sealed record GitHubExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Operation,
    string Repository,
    int? StatusCode,
    TimeSpan? Elapsed,
    string? Detail);

/// <summary>GitHub 执行报告的编解码。</summary>
internal static class GitHubReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(GitHubExecutionReportPayload payload) =>
        new(
            GitHubExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                GitHubExecutionReportJson.WriteOptions.GetTypeInfo(typeof(GitHubExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static GitHubExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(GitHubExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {GitHubExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static GitHubExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != GitHubExecutionReports.Format)
        {
            throw new FormatException($"不支持的 GitHub 执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                GitHubExecutionReportJson.Default.GitHubExecutionReportPayload)
                ?? throw new FormatException("GitHub 执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"GitHub 执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>GitHub 执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GitHubExecutionReportPayload))]
internal sealed partial class GitHubExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}
