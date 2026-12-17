using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>读取文件的输入。</summary>
internal sealed record ReadFileInput(
    [property: JsonRequired, Description("相对路径基准目录的文件路径")] string Path,
    [property: Description("起始行号，整数，缺省 1")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? From = null,
    [property: Description("结束行号，整数，缺省读到文件尾")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? To = null,
    [property: Description($"读取末尾行数，整数，与 {LineRange.FromName}、{LineRange.ToName} 互斥")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? Tail = null,
    [property: Description("正文总字符上限，整数，缺省 10000，最大 50000")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? MaxChars = null) : IToolInput;

/// <summary>搜索文本的输入。</summary>
internal sealed record SearchTextInput(
    [property: JsonRequired, Description("要搜索的文本，regex 为假时按字面文本解释，为真时按 .NET 正则解释，空拒绝")] string Pattern,
    [property: Description("相对路径基准目录的目录或文件路径列表，省略时搜索整个路径基准目录")] IReadOnlyList<string>? Paths = null,
    [property: Description("只包含名称匹配的文件，支持 * 与 ?，区分大小写，省略时不限制")] IReadOnlyList<string>? Include = null,
    [property: Description("排除名称匹配的文件或目录，支持 * 与 ?，区分大小写，目录命中时整棵子树排除")] IReadOnlyList<string>? Exclude = null,
    [property: Description("pattern 是否按正则表达式解释，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Regex = false,
    [property: Description("要求 pattern 在范围内恰好出现 1 次，同一行多处按多次计，出现 0 次或多次时调用失败，多次时列出已定位的匹配行，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Unique = false,
    [property: Description("每个文件只返回首个匹配，与 unique 互斥，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool FirstPerFile = false,
    [property: Description("是否返回匹配内容与完整长度，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool IncludeText = false) : IToolInput;

/// <summary>列出目录的输入。</summary>
internal sealed record ListDirectoryInput(
    [property: Description("相对路径基准目录的目录路径，缺省为路径基准目录")] string? Path = null,
    [property: Description("只包含名称匹配的条目，支持 * 与 ?，区分大小写，省略时不限制")] IReadOnlyList<string>? Include = null,
    [property: Description("排除名称匹配的条目，支持 * 与 ?，区分大小写，目录命中时整棵子树排除")] IReadOnlyList<string>? Exclude = null,
    [property: Description("递归列出全部层级，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Recursive = false,
    [property: Description("最大层级，整数，1 只列直接子项，2 包含下一层，与 recursive 互斥")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? Depth = null,
    [property: Description("条目类型，all、file 或 directory，缺省 all")] string? Kind = null) : IToolInput;

/// <summary>取文件信息的输入。</summary>
internal sealed record GetFileInfoInput(
    [property: JsonRequired, Description("相对路径基准目录的文件路径")] string Path) : IToolInput;

/// <summary>写入文件的输入。</summary>
internal sealed record WriteFileInput(
    [property: JsonRequired, Description("相对路径基准目录的文件路径")] string Path,
    [property: JsonRequired, Description("要写入文件的文本")] string Content,
    [property: Description("写回编码，支持 utf-8、utf-8-bom、utf-16、utf-16be，缺省 utf-8 不带 BOM")] string? Encoding = null,
    [property: Description("追加写入文件末尾，布尔，缺省为假表示覆盖")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Append = false) : IToolInput;

/// <summary>批量替换文本的输入。</summary>
internal sealed record ReplaceTextInput(
    [property: JsonRequired, Description("相对路径基准目录的目录或文件路径列表，目录递归展开")] IReadOnlyList<string> Paths,
    [property: JsonRequired, Description("要查找的文本，regex 为假时按字面文本解释，为真时按 .NET 正则解释，空拒绝")] string Pattern,
    [property: JsonRequired, Description("替换后的文本，可为空用于删除；regex 为真时按 .NET 替换模板解释分组引用")] string Replacement,
    [property: Description("只包含名称匹配的文件，支持 * 与 ?，区分大小写，省略时不限制")] IReadOnlyList<string>? Include = null,
    [property: Description("排除名称匹配的文件或目录，支持 * 与 ?，区分大小写，目录命中时整棵子树排除")] IReadOnlyList<string>? Exclude = null,
    [property: Description("pattern 是否按正则表达式解释，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Regex = false,
    [property: Description("只报告将发生的替换，不写入文件，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool DryRun = false,
    [property: Description("写回编码，支持 utf-8、utf-8-bom、utf-16、utf-16be，缺省保留各文件编码；给出时所有写回文件使用该编码")] string? Encoding = null) : IToolInput;

/// <summary>移动文件或目录的输入。</summary>
internal sealed record MoveFileInput(
    [property: JsonRequired, Description("相对路径基准目录的现有文件或目录路径")] string Source,
    [property: JsonRequired, Description("相对路径基准目录的移动后完整路径")] string Target) : IToolInput;

/// <summary>删除文件或目录的输入。</summary>
internal sealed record DeleteFileInput(
    [property: JsonRequired, Description("相对路径基准目录的现有文件或目录路径")] string Path,
    [property: Description("删除目录时是否连同其内容一起删除，布尔，缺省为假")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Recursive = false) : IToolInput;