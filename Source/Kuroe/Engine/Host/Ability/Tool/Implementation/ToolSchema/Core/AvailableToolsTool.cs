using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.ToolSchema;

/// <summary>工具清单查询工具：列出当前执行实际可调用的工具及其路径、调用名、说明与输入参数名。</summary>
public sealed class AvailableToolsTool
{
    private readonly IReadOnlyList<ToolDefinition> _definitions;

    /// <summary>列出当前执行可用工具的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("ListAvailableTools"),
        "列出当前执行可调用的工具：完整路径、模型调用名、说明与输入参数名。",
        ToolInputSchema.Empty,
        AvailableToolsToolJson.Default.AvailableToolsData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用当前执行可用工具的定义建立工具。</summary>
    public AvailableToolsTool(IReadOnlyList<ToolDefinition> definitions)
    {
        _definitions = definitions;
        Function = ToolFunction.Bind(Definition, List);
    }

    /// <summary>当前执行可用工具清单。</summary>
    private ErrorOr<ToolPayload> List()
    {
        AvailableToolsData data = new(
        [
            .. _definitions.Select(definition => new AvailableToolData(
                definition.Path.Value,
                definition.Path.CallName.Value,
                definition.Description,
                ParameterNames(definition.InputSchema.Json))),
        ]);

        return ToolDataJson.Payload(data, AvailableToolsToolJson.Default.AvailableToolsData);
    }

    /// <summary>输入 schema 的属性名，按 schema 声明顺序。</summary>
    private static IReadOnlyList<string> ParameterNames(JsonElement schema) =>
        schema.TryGetProperty("properties", out JsonElement properties)
            ? [.. properties.EnumerateObject().Select(property => property.Name)]
            : [];
}

/// <summary>当前执行可调用的工具清单。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AvailableToolsData(
    [property: Description("当前执行可调用的工具，按工具面声明顺序。")]
    IReadOnlyList<AvailableToolData> Tools) : IToolData;

/// <summary>当前执行可调用的单个工具。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AvailableToolData(
    [property: Description("工具完整路径。")] string Path,
    [property: Description("模型调用名。")] string CallName,
    [property: Description("工具说明。")] string Description,
    [property: Description("输入参数名，按 schema 声明顺序。")]
    IReadOnlyList<string> Parameters);

/// <summary>工具清单查询的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AvailableToolsData))]
internal sealed partial class AvailableToolsToolJson : JsonSerializerContext;
