using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.Source;

/// <summary>导出资料条目类型。</summary>
public enum SourceEntryKind
{
    /// <summary>文件。</summary>
    [JsonStringEnumMemberName("file")]
    File,

    /// <summary>目录。</summary>
    [JsonStringEnumMemberName("directory")]
    Directory,
}

/// <summary>导出资料目录列表结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceListData(
    [property: Description("相对路径。")] string Path,
    [property: Description("返回的目录条目，不超过条目上限。")] IReadOnlyList<SourceEntryData> Entries,
    [property: Description("截断前的条目总数。")] int TotalEntries,
    [property: Description("条目是否被截断。")] bool Truncated) : IToolData;

/// <summary>导出资料目录中的一个条目。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceEntryData(
    [property: Description("条目名。")] string Name,
    [property: Description("条目类型。")] SourceEntryKind Type);

/// <summary>导出资料按行读取结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceReadData(
    [property: Description("文件路径。")] string Path,
    [property: Description("起始行号。")] int From,
    [property: Description("结束行号。")] int? To,
    IReadOnlyList<SourceLineData> Lines,
    [property: Description("请求的结束行是否超出文件尾。")] bool ToBeyondEnd,
    [property: Description("读取内容是否被截断。")] bool Truncated) : IToolData;

/// <summary>导出资料读取中的一行。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceLineData(
    [property: Description("行号，从 1 起。")] int Number,
    [property: Description("行内容。")] string Text,
    [property: Description("行尾终止符，没有时为空。")] string? Terminator,
    [property: Description("该行是否被截断。")] bool Truncated);

/// <summary>导出资料工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SourceListData))]
[JsonSerializable(typeof(SourceReadData))]
[JsonSerializable(typeof(ListSourceDirectoryInput))]
[JsonSerializable(typeof(ReadSourceFileInput))]
internal partial class SourceToolJson : JsonSerializerContext;
