using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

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
    [property: Description("路径字段的基准目录，绝对路径。")] string BasePath,
    [property: Description("相对 basePath 的目录路径。")] string Path,
    [property: Description("返回的目录条目，不超过条目上限。")] IReadOnlyList<SourceEntryData> Entries,
    [property: Description("截断前的条目总数。")] int TotalEntries,
    [property: Description("条目是否被截断。")] bool Truncated) : IToolData;

/// <summary>导出资料目录中的一个条目。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceEntryData(
    [property: Description("相对 basePath 的路径。")] string Path,
    [property: Description("条目类型。")] SourceEntryKind Type);

/// <summary>导出资料读取结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SourceReadData(
    [property: Description("路径字段的基准目录，绝对路径。")] string BasePath,
    [property: Description("相对 basePath 的文件路径。")] string Path,
    [property: Description("文本的起始行号，空文件为 1。")] int From,
    [property: Description("文本覆盖到的最后一行，截断时可能只有前缀，空文件为 1。")] int To,
    [property: Description("范围内的原文。")] string Text,
    [property: Description("请求的结束行是否超出文件尾。字符预算先触发时为假。")] bool ToBeyondEnd,
    [property: Description("读取内容是否因字符预算被截断。")] bool Truncated) : IToolData;

/// <summary>导出资料工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SourceListData))]
[JsonSerializable(typeof(SourceReadData))]
[JsonSerializable(typeof(ListSourceDirectoryInput))]
[JsonSerializable(typeof(ReadSourceFileInput))]
internal sealed partial class SourceToolJson : JsonSerializerContext;
