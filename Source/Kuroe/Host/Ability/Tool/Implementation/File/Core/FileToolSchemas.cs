using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>文件工具的返回 schema，由各 data 类型生成。</summary>
static class FileToolSchemas
{
    /// <summary>读取文件结果。</summary>
    public static JsonElement Read { get; } =
        Result(ToolDataJson.Union(
            ToolDataJson.Schema(FileToolJson.Default.FileReadRawData),
            ToolDataJson.Schema(FileToolJson.Default.FileReadLinesData)));

    /// <summary>写入文件结果。</summary>
    public static JsonElement Write { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileWriteData));

    /// <summary>搜索文本结果。</summary>
    public static JsonElement Search { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileSearchData));

    /// <summary>批量替换结果。</summary>
    public static JsonElement Replace { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileReplaceData));

    /// <summary>目录列表结果。</summary>
    public static JsonElement List { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileListData));

    /// <summary>文件信息结果。</summary>
    public static JsonElement Info { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileInfoData));

    /// <summary>移动结果。</summary>
    public static JsonElement Move { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileMoveData));

    /// <summary>删除结果。</summary>
    public static JsonElement Delete { get; } =
        Result(ToolDataJson.Schema(FileToolJson.Default.FileDeleteData));

    /// <summary>把 data schema 包成完整返回 schema。</summary>
    private static JsonElement Result(JsonElement data) => ToolReturnSchema.Of(data);
}
