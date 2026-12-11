using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>目录条目类型。</summary>
public enum FileEntryKind
{
    /// <summary>文件。</summary>
    [JsonStringEnumMemberName("file")]
    File,

    /// <summary>目录。</summary>
    [JsonStringEnumMemberName("directory")]
    Directory,
}

/// <summary>按原文读取文件的结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileReadRawData(
    [property: Description("相对路径基准目录的文件路径。")] string Path,
    [property: Description("按原文读取时的文本。")] string Text,
    [property: Description("读取内容是否被截断。")] bool Truncated) : IToolData;

/// <summary>按行读取文件的结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileReadLinesData(
    [property: Description("相对路径基准目录的文件路径。")] string Path,
    [property: Description("实际起始行号。")] int From,
    [property: Description("实际结束行号。")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? To,
    [property: Description("按行读取到的内容。")] IReadOnlyList<FileReadLineData> Lines,
    [property: Description("请求的结束行是否超出文件尾。")] bool ToBeyondEnd,
    [property: Description("读取内容是否被截断。")] bool Truncated) : IToolData;

/// <summary>按行读取中的一行。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileReadLineData(
    [property: Description("行号，从 1 起。")] int Number,
    [property: Description("行内容。")] string Text,
    [property: Description("行尾终止符，没有时为空。")] string? Terminator,
    [property: Description("该行是否被截断。")] bool Truncated);

/// <summary>写入文件的结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileWriteData(
    [property: Description("相对路径基准目录的文件路径。")] string Path,
    [property: Description("写入的字符数。")] int Characters,
    [property: Description("是否追加写入。")] bool Append) : IToolData;

/// <summary>目录列表结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileListData(
    [property: Description("相对路径基准目录的目录路径。")] string Path,
    [property: Description("返回的目录条目，不超过条目上限。")] IReadOnlyList<FileEntryData> Entries,
    [property: Description("截断前的条目总数。")] int TotalEntries,
    [property: Description("条目是否被截断。")] bool Truncated) : IToolData;

/// <summary>目录中的一个条目。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileEntryData(
    [property: Description("相对路径。")] string Path,
    [property: Description("条目的类型。")] FileEntryKind Type);

/// <summary>文件信息结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileInfoData(
    [property: Description("相对路径基准目录的文件路径。")] string Path,
    [property: Description("文件字节数。")] long Size,
    [property: Description("创建时间。")] string Created,
    [property: Description("最后修改时间。")] string Modified,
    [property: Description("最后访问时间。")] string Accessed,
    [property: Description("文件属性。")] FileAttributesData Attributes) : IToolData;

/// <summary>文件属性。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileAttributesData(
    [property: Description("是否只读。")] bool ReadOnly,
    [property: Description("是否隐藏。")] bool Hidden,
    [property: Description("是否系统文件。")] bool System,
    [property: Description("是否归档。")] bool Archive);

/// <summary>移动文件或目录的结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileMoveData(
    [property: Description("源路径。")] string Source,
    [property: Description("目标路径。")] string Target) : IToolData;

/// <summary>删除文件或目录的结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileDeleteData(
    [property: Description("被删除的路径。")] string Path,
    [property: Description("被删除条目的类型。")] FileEntryKind Kind) : IToolData;

/// <summary>文本搜索结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileSearchData(
    [property: Description("匹配集合，每个匹配一项。")] IReadOnlyList<FileSearchMatchData> Matches,
    [property: Description("扫描的文件数。")] int ScannedFiles,
    [property: Description("匹配总数。")] int Occurrences,
    [property: Description("展示预算是否耗尽或返回的匹配内容是否被截断。")] bool Truncated) : IToolData;

/// <summary>文本搜索中的一处匹配。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileSearchMatchData(
    [property: Description("匹配文件的完整路径。")] string Path,
    [property: Description("匹配起始行号，从 1 起。")] int Line,
    [property: Description("匹配起始位置在起始行内的偏移，从 0 起。")] int Offset,
    [property: Description("匹配结束行号，从 1 起。")] int EndLine,
    [property: Description("匹配结束位置在结束行内的偏移，从 0 起，结束位置不包含在匹配内。")] int EndOffset,
    [property: Description("匹配内容，保留原文换行，最多返回 1000 个字符。")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Text = null,
    [property: Description("匹配内容的完整字符数。")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? Length = null,
    [property: Description("匹配内容是否被截断。")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? Truncated = null);

/// <summary>批量替换结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileReplaceData(
    [property: Description("逐文件结果，不超过明细上限，每个文件的匹配行号不超过行号上限。")] IReadOnlyList<FileReplaceFileData> Files,
    [property: Description("扫描的文件数。")] int ScannedFiles,
    [property: Description("成功修改的文件数。")] int ChangedFiles,
    [property: Description("成功替换的总处数。")] int TotalReplacements,
    [property: Description("是否为预演。")] bool DryRun,
    [property: Description("截断前的逐文件结果总数。")] int TotalFiles,
    [property: Description("逐文件结果是否被截断。")] bool Truncated) : IToolData;

/// <summary>批量替换中一个文件的结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileReplaceFileData(
    [property: Description("文件的完整路径。")] string Path,
    [property: Description("替换处数。")] int Replacements,
    [property: Description("匹配起始行号，按上限截断。")] IReadOnlyList<int> Lines,
    [property: Description("截断前的匹配行总数。")] int TotalLines,
    [property: Description("匹配行号是否被截断。")] bool LinesTruncated,
    [property: Description("失败原因，成功时为空。")]
    [property: JsonRequired]
    string? Error);

/// <summary>文件工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(FileReadRawData))]
[JsonSerializable(typeof(FileReadLinesData))]
[JsonSerializable(typeof(FileWriteData))]
[JsonSerializable(typeof(FileListData))]
[JsonSerializable(typeof(FileInfoData))]
[JsonSerializable(typeof(FileMoveData))]
[JsonSerializable(typeof(FileDeleteData))]
[JsonSerializable(typeof(FileSearchData))]
[JsonSerializable(typeof(FileReplaceData))]
[JsonSerializable(typeof(ReadFileInput))]
[JsonSerializable(typeof(SearchTextInput))]
[JsonSerializable(typeof(ListDirectoryInput))]
[JsonSerializable(typeof(GetFileInfoInput))]
[JsonSerializable(typeof(WriteFileInput))]
[JsonSerializable(typeof(ReplaceTextInput))]
[JsonSerializable(typeof(MoveFileInput))]
[JsonSerializable(typeof(DeleteFileInput))]
internal partial class FileToolJson : JsonSerializerContext;
