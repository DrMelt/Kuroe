using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>命令工具的 data：命令调用、退出码、合并输出与截断标记。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CommandToolData(
    [property: Description("实际执行的命令调用。")] CommandInvocationData Invocation,
    [property: Description("进程退出码。")] int ExitCode,
    [property: Description("标准输出与标准错误合并后的文本。")] string Output,
    [property: Description("输出是否超过上限而被截断。")] bool Truncated) : IToolData;

/// <summary>命令调用：程序、实参与工作目录。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CommandInvocationData(
    [property: Description("执行的程序。")] string Program,
    [property: Description("传给程序的实参，按执行顺序。")] IReadOnlyList<string> Arguments,
    [property: Description("进程的工作目录。")] string WorkingDirectory);

/// <summary>命令工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CommandToolData))]
[JsonSerializable(typeof(CommandInvocationData))]
[JsonSerializable(typeof(CommandToolInput))]
public partial class CommandToolJson : JsonSerializerContext;
