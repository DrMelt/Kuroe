using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool;

/// <summary>工具成功数据的基类：类型化 data 同时用于序列化和生成返回 schema。摘要可选。</summary>
public abstract record ToolData
{
    /// <summary>工具结果的人类可读摘要，可选。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Summary { get; init; }
}

/// <summary>为无法由静态类型完整表达的数据属性补充 schema 片段。</summary>
/// <param name="json">要合并到属性 schema 的 JSON 对象。</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ToolSchemaAttribute(string json) : Attribute
{
    /// <summary>schema 片段。</summary>
    public string Json { get; } = json;
}

/// <summary>类型化工具数据的序列化与 schema 生成入口。实际 JSON 与 schema 使用同一个 JSON 类型元数据。</summary>
public static class ToolDataJson
{
    private static readonly JsonSchemaExporterOptions Exporter = new()
    {
        TreatNullObliviousAsNonNullable = true,
        TransformSchemaNode = Describe,
    };

    /// <summary>按类型元数据生成 data schema。</summary>
    public static JsonElement Schema<T>(JsonTypeInfo<T> typeInfo) where T : ToolData
    {
        JsonNode? node = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo, Exporter);
        if (node is not JsonObject)
        {
            throw new InvalidOperationException($"工具数据 {typeof(T).Name} 的 schema 不是对象。");
        }

        using JsonDocument document = JsonDocument.Parse(node.ToJsonString());

        return document.RootElement.Clone();
    }

    /// <summary>按类型元数据序列化 data，结果必须是 JSON 对象。</summary>
    public static ToolPayload Payload<T>(T data, JsonTypeInfo<T> typeInfo) where T : ToolData =>
        JsonSerializer.SerializeToNode(data, typeInfo) is JsonObject payload
            ? ToolPayload.FromObject(payload)
            : throw new InvalidOperationException($"工具数据 {typeof(T).Name} 的序列化结果不是对象。");

    /// <summary>把多个 data schema 合成为 anyOf。</summary>
    public static JsonElement Union(params JsonElement[] schemas)
    {
        JsonArray anyOf = [.. schemas.Select(schema => JsonNode.Parse(schema.GetRawText()))];
        using JsonDocument document = JsonDocument.Parse(new JsonObject { ["anyOf"] = anyOf }.ToJsonString());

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
                schema ??= new JsonObject();
                foreach ((string name, JsonNode? value) in fragment)
                {
                    schema[name] = value?.DeepClone();
                }
            }

            if (Description(attributes) is { } description)
            {
                schema ??= new JsonObject();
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