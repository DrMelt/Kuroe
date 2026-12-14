using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Results;

/// <summary>按 JSON 类型元数据生成 schema：补充属性说明、字符串枚举与 schema 片段。schema 角色类型共用这套规则。</summary>
internal static class ToolJsonSchema
{
    private static readonly JsonSchemaExporterOptions Exporter = new()
    {
        TreatNullObliviousAsNonNullable = true,
        TransformSchemaNode = Describe,
    };

    private static readonly JsonSchemaExporterOptions InputExporter = new()
    {
        TreatNullObliviousAsNonNullable = true,
        TransformSchemaNode = DescribeInput,
    };

    /// <summary>按类型元数据生成 schema，可补充顶层说明。</summary>
    public static JsonElement Of(JsonTypeInfo typeInfo, string? description = null) =>
        Build(typeInfo, description, Exporter);

    /// <summary>按泛型类型元数据生成 schema，可补充顶层说明。</summary>
    public static JsonElement Of<T>(JsonTypeInfo<T> typeInfo, string? description = null) =>
        Of((JsonTypeInfo)typeInfo, description);

    /// <summary>按输入类型元数据生成 schema。输入中的 null 与未给出同义，schema 不表达 null。</summary>
    public static JsonElement Input(JsonTypeInfo typeInfo) =>
        Build(typeInfo, null, InputExporter);

    /// <summary>按泛型输入类型元数据生成 schema。输入中的 null 与未给出同义，schema 不表达 null。</summary>
    public static JsonElement Input<T>(JsonTypeInfo<T> typeInfo) =>
        Input((JsonTypeInfo)typeInfo);

    private static JsonElement Build(
        JsonTypeInfo typeInfo,
        string? description,
        JsonSchemaExporterOptions exporter)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        JsonNode? node = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo, exporter);
        JsonObject schema = node as JsonObject
            ?? new JsonObject { ["anyOf"] = new JsonArray(node) };

        if (!string.IsNullOrEmpty(description) && !schema.ContainsKey("description"))
        {
            schema["description"] = description;
        }

        using JsonDocument document = JsonDocument.Parse(schema.ToJsonString());

        return document.RootElement.Clone();
    }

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

    /// <summary>补充属性说明与字符串枚举类型，并去掉输入 schema 中的 null。</summary>
    private static JsonNode DescribeInput(JsonSchemaExporterContext context, JsonNode node) =>
        RemoveNull(Describe(context, node));

    /// <summary>去掉 type 数组与 anyOf 分支中的 null。</summary>
    private static JsonNode RemoveNull(JsonNode node)
    {
        if (node is JsonObject schema)
        {
            if (schema["type"] is JsonArray types)
            {
                foreach (JsonNode? type in types.Where(IsNull).ToArray())
                {
                    types.Remove(type!);
                }

                if (types.Count == 1 && types[0] is JsonNode only)
                {
                    schema["type"] = only.DeepClone();
                }
                else if (types.Count == 0)
                {
                    schema.Remove("type");
                }
            }

            if (schema["anyOf"] is JsonArray branches)
            {
                foreach (JsonNode? branch in branches.Where(IsNullSchema).ToArray())
                {
                    branches.Remove(branch!);
                }
            }

            foreach (KeyValuePair<string, JsonNode?> property in schema.ToArray())
            {
                if (property.Value is JsonNode child)
                {
                    RemoveNull(child);
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (JsonNode child in array.OfType<JsonNode>())
            {
                RemoveNull(child);
            }
        }

        return node;
    }

    /// <summary>节点是否为字符串 null。</summary>
    private static bool IsNull(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) && text == "null";

    /// <summary>节点是否为只声明 null 类型的 schema。</summary>
    private static bool IsNullSchema(JsonNode? node) =>
        node is JsonObject { Count: 1 } schema && schema["type"] is JsonNode type && IsNull(type);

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
