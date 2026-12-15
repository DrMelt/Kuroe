using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.ToolSchema;

/// <summary>工具返回 schema 查询工具：按当前执行可用工具返回指定工具的返回 JSON Schema。</summary>
public sealed class SchemaTool
{
    private readonly IReadOnlyList<ToolDefinition> _definitions;

    /// <summary>查询指定工具返回 schema 的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("GetToolSchema"),
        "返回指定工具的返回 JSON Schema：成功与失败 envelope 以及 data 的形状。tool 写本执行可用工具的路径或模型调用名。",
        ToolInputSchema.FromType(SchemaToolJson.Default.GetToolSchemaInput),
        SchemaToolJson.Default.ToolSchemaData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用当前执行可用工具的定义建立工具。</summary>
    public SchemaTool(IReadOnlyList<ToolDefinition> definitions)
    {
        _definitions = definitions;
        Function = ToolFunction.Bind(Definition, SchemaToolJson.Default.GetToolSchemaInput, Resolve);
    }

    /// <summary>按工具路径或模型调用名取返回 schema，找不到可用工具时拒绝调用。</summary>
    private ErrorOr<ToolPayload> Resolve(GetToolSchemaInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Tool))
        {
            return ToolErrors.Argument("工具名不能为空。");
        }

        string name = input.Tool.Trim();
        ToolDefinition? target = _definitions.FirstOrDefault(definition =>
            string.Equals(definition.Path.Value, name, StringComparison.Ordinal)
            || string.Equals(definition.Path.CallName.Value, name, StringComparison.Ordinal));

        if (target is null)
        {
            return ToolErrors.Argument($"找不到本执行可用的工具 {name}。");
        }

        return ToolDataJson.Payload(
            new ToolSchemaData(target.Path.Value, target.ReturnSchema.Json),
            SchemaToolJson.Default.ToolSchemaData);
    }
}

/// <summary>查询工具返回 schema 的输入。</summary>
internal sealed record GetToolSchemaInput(
    [property: JsonRequired, Description("目标工具的完整路径或模型调用名")] string Tool) : IToolInput;

/// <summary>指定工具的返回 schema。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ToolSchemaData(
    [property: Description("被查询工具的完整路径。")] string Tool,
    [property: Description("目标工具的返回 JSON Schema，描述成功与失败 envelope 以及 data 的形状。")]
    [property: ToolSchema("""{"type":"object"}""")]
    JsonElement ReturnSchema) : IToolData;

/// <summary>工具返回 schema 查询的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ToolSchemaData))]
[JsonSerializable(typeof(GetToolSchemaInput))]
internal sealed partial class SchemaToolJson : JsonSerializerContext;
