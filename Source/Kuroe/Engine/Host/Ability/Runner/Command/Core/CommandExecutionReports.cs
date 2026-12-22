using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Command;

/// <summary>命令执行器的身份与报告格式。</summary>
public static class CommandExecutionReports
{
    /// <summary>命令执行器的身份。</summary>
    public static ExecutorIdentity Executor { get; } = new("host.ability.runner.command");

    /// <summary>报告格式名。</summary>
    internal const string Format = "command.execution.report.v1";
}

/// <summary>一次命令执行留下的报告：阶段、程序、参数、工作目录、超时、退出码、耗时、输出字符数、失败说明与输出截断标记。</summary>
/// <param name="Phase">执行阶段。</param>
/// <param name="Program">执行的程序。</param>
/// <param name="Arguments">展开后逐项传给程序的参数。</param>
/// <param name="WorkingDirectory">实际使用的工作目录，未解析出时为空。</param>
/// <param name="TimeoutSeconds">声明的等待上限秒数。</param>
/// <param name="TimedOut">是否因超过等待上限被终止。</param>
/// <param name="ExitCode">进程退出码，未启动或超时为空。</param>
/// <param name="Elapsed">本次执行耗时，尚未结束时为空。</param>
/// <param name="OutputChars">本次取得的输出字符数，输出被截断时为截断后的长度。</param>
/// <param name="Detail">失败说明，成功时为空。</param>
/// <param name="Truncated">输出是否因声明上限被截断。</param>
internal sealed record CommandExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Program,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory,
    int TimeoutSeconds,
    bool TimedOut,
    int? ExitCode,
    TimeSpan? Elapsed,
    int OutputChars,
    string? Detail,
    bool Truncated = false);

/// <summary>命令执行报告的编解码。</summary>
internal static class CommandReportCodec
{
    /// <summary>把报告写成执行报告。</summary>
    internal static ExecutionPayload Encode(CommandExecutionReportPayload payload) =>
        new(
            CommandExecutionReports.Format,
            JsonSerializer.Serialize(
                payload,
                CommandExecutionReportJson.WriteOptions.GetTypeInfo(typeof(CommandExecutionReportPayload))));

    /// <summary>从执行数据取出本格式的报告并读回。</summary>
    internal static CommandExecutionReportPayload Read(ExecutionData data) =>
        Decode(data.Find(CommandExecutionReports.Format)
            ?? throw new FormatException($"执行数据没有格式为 {CommandExecutionReports.Format} 的载荷。"));

    /// <summary>从执行报告读回。</summary>
    internal static CommandExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format != CommandExecutionReports.Format)
        {
            throw new FormatException($"不支持的命令执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                CommandExecutionReportJson.Default.CommandExecutionReportPayload)
                ?? throw new FormatException("命令执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"命令执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>命令执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CommandExecutionReportPayload))]
internal sealed partial class CommandExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}