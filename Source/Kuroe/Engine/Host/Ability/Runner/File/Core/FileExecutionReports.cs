using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件读写两类执行器的身份与报告格式。</summary>
public static class FileExecutionReports
{
    /// <summary>文件读取执行器的身份。</summary>
    public static ExecutorIdentity ReadExecutor { get; } = new("host.ability.runner.file.read");

    /// <summary>文件写入执行器的身份。</summary>
    public static ExecutorIdentity WriteExecutor { get; } = new("host.ability.runner.file.write");

    /// <summary>文件读取报告格式名。</summary>
    internal const string ReadFormat = "file.read.execution.report.v1";

    /// <summary>文件写入报告格式名。</summary>
    internal const string WriteFormat = "file.write.execution.report.v1";
}

/// <summary>一次文件读写留下的报告：阶段、动作、目标路径、字节数、字符数、是否截断、拒绝原因与失败说明。</summary>
/// <param name="Phase">执行阶段。</param>
/// <param name="Action">本次动作，读取或写入。</param>
/// <param name="Path">文件中写下的路径原文。</param>
/// <param name="Bytes">目标文件字节数，未能取得时为空。</param>
/// <param name="Chars">本次读入或写入的字符数。</param>
/// <param name="Truncated">读取内容是否被字符上限截断，写入恒为否。</param>
/// <param name="Rejection">写入因上限未执行时的拒绝原因，其他情况为空。</param>
/// <param name="Detail">失败说明，成功时为空。</param>
internal sealed record FileExecutionReportPayload(
    ExecutionReportPhase Phase,
    string Action,
    string Path,
    long? Bytes,
    int Chars,
    bool Truncated,
    string? Rejection,
    string? Detail);

/// <summary>文件执行报告的编解码，读取与写入各用一种格式。</summary>
internal static class FileReportCodec
{
    /// <summary>把读取报告写成执行报告。</summary>
    internal static ExecutionPayload EncodeRead(FileExecutionReportPayload payload) =>
        new(
            FileExecutionReports.ReadFormat,
            JsonSerializer.Serialize(
                payload,
                FileExecutionReportJson.WriteOptions.GetTypeInfo(typeof(FileExecutionReportPayload))));

    /// <summary>把写入报告写成执行报告。</summary>
    internal static ExecutionPayload EncodeWrite(FileExecutionReportPayload payload) =>
        new(
            FileExecutionReports.WriteFormat,
            JsonSerializer.Serialize(
                payload,
                FileExecutionReportJson.WriteOptions.GetTypeInfo(typeof(FileExecutionReportPayload))));

    /// <summary>从执行数据取出指定格式的文件执行报告并读回。</summary>
    internal static FileExecutionReportPayload Read(ExecutionData data, string format)
    {
        if (format is not (FileExecutionReports.ReadFormat or FileExecutionReports.WriteFormat))
        {
            throw new FormatException($"不支持的文件执行报告格式 {format}。");
        }

        return Decode(data.Find(format)
            ?? throw new FormatException($"执行数据没有格式为 {format} 的载荷。"));
    }

    /// <summary>从执行报告读回，格式不属于文件执行报告时失败。</summary>
    internal static FileExecutionReportPayload Decode(ExecutionPayload report)
    {
        if (report.Format is not (FileExecutionReports.ReadFormat or FileExecutionReports.WriteFormat))
        {
            throw new FormatException($"不支持的文件执行报告格式 {report.Format}。");
        }

        try
        {
            return JsonSerializer.Deserialize(
                report.Payload,
                FileExecutionReportJson.Default.FileExecutionReportPayload)
                ?? throw new FormatException("文件执行报告为空。");
        }
        catch (JsonException exception)
        {
            throw new FormatException($"文件执行报告无法读取：{exception.Message}", exception);
        }
    }
}

/// <summary>文件执行报告的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FileExecutionReportPayload))]
internal sealed partial class FileExecutionReportJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}