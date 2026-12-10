using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Results;

/// <summary>按 JSON 类型元数据生成 schema：补充属性说明、字符串枚举与 schema 片段。schema 角色类型共用这套规则。</summary>
internal static class ToolJsonSchema
{
    private static readonly JsonSchemaExporterOptions Exporter = new()
    {
        TreatNullObliviousAsNonNullable = true,
        TransformSchemaNode = Describe,
    };

    /// <summary>按类型元数据生成 schema，可补充顶层说明。</summary>
    public static JsonElement Of(JsonTypeInfo typeInfo, string? description = null)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        JsonNode? node = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo, Exporter);
        JsonObject schema = node as JsonObject
            ?? new JsonObject { ["anyOf"] = new JsonArray(node) };

        if (!string.IsNullOrEmpty(description) && !schema.ContainsKey("description"))
        {
            schema["description"] = description;
        }

        using JsonDocument document = JsonDocument.Parse(schema.ToJsonString());

        return document.RootElement.Clone();
    }

    /// <summary>按泛型类型元数据生成 schema，可补充顶层说明。</summary>
    public static JsonElement Of<T>(JsonTypeInfo<T> typeInfo, string? description = null) =>
        Of((JsonTypeInfo)typeInfo, description);

    /// <summary>补充属性说明与字符串枚举类型。</summary>
    private static JsonNode Describe(JsonSchemaExporterContext context, JsonNode node)
    {
        JsonObject? schema = node as JsonObject;
        if (context.PropertyInfo?.AttributeProvider is { } attributes)
        {
            if (attributes.GetCustomAttributes(typeof(ToolSchemaAttribute), false)
                .OfType<ToolSchemaAttribute>()
                .FirstOrDefault() is { } overlay
                && JsonNode.Parse(overlay.Json) is JsonObject fragment)
            {
                schema ??= [];
                foreach ((string name, JsonNode? value) in fragment)
                {
                    schema[name] = value?.DeepClone();
                }
            }

            if (Description(attributes) is { } description)
            {
                schema ??= [];
                schema["description"] = description;
            }
        }

        if (schema is not null
            && !schema.ContainsKey("type")
            && schema["enum"] is JsonArray values
            && values.Count > 0
            && values.All(IsString))
        {
            schema["type"] = "string";
        }

        return schema ?? node;
    }

    /// <summary>读取属性上的说明文本。</summary>
    private static string? Description(ICustomAttributeProvider? attributes) =>
        attributes?
            .GetCustomAttributes(typeof(DescriptionAttribute), false)
            .OfType<DescriptionAttribute>()
            .FirstOrDefault()?
            .Description;

    /// <summary>枚举值是否为字符串。</summary>
    private static bool IsString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out _);
}