using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;

namespace Kuroe.Host.Ability.Tool.Implementation.Source;

/// <summary>列出导出目录的输入。</summary>
internal sealed record ListSourceDirectoryInput(
    [property: Description("相对导出目录的目录路径，缺省为导出目录根")] string? Path = null) : IToolInput;

/// <summary>读取导出文件的输入。</summary>
internal sealed record ReadSourceFileInput(
    [property: JsonRequired, Description("相对导出目录的文件路径")] string Path,
    [property: Description("起始行号，整数，缺省 1")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? From = null,
    [property: Description("结束行号，整数，缺省读到文件尾")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? To = null,
    [property: Description("正文总字符上限，整数，缺省 10000，最大 50000")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? MaxChars = null) : IToolInput;