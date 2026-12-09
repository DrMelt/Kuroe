using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Shared;

/// <summary>命令工具的 data：命令行、退出码、合并输出与截断标记。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CommandToolData(
    [property: Description("实际执行的命令行展示文本。")] string Command,
    [property: Description("进程退出码。")] int ExitCode,
    [property: Description("标准输出与标准错误合并后的文本。")] string Output,
    [property: Description("输出是否超过上限而被截断。")] bool Truncated) : IToolData;

/// <summary>命令工具的返回 schema，由 data 类型生成。</summary>
public static class CommandToolSchemas
{
    /// <summary>命令工具的完整返回 schema。</summary>
    public static JsonElement Result { get; } =
        ToolReturnSchema.Of(ToolDataJson.Schema(CommandToolJson.Default.CommandToolData));
}

/// <summary>命令工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CommandToolData))]
public partial class CommandToolJson : JsonSerializerContext;
