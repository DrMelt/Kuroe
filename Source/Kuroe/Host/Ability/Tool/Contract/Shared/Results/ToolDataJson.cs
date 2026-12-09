using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Results;

/// <summary>类型化工具数据的序列化与 schema 生成入口。实际 JSON 与 schema 使用同一个 JSON 类型元数据。</summary>
public static class ToolDataJson
{
    /// <summary>按类型元数据生成 data schema。</summary>
    public static JsonElement Schema<T>(JsonTypeInfo<T> typeInfo) where T : IToolData
    {
        JsonElement schema = ToolJsonSchema.Of(typeInfo);
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"工具数据 {typeof(T).Name} 的 schema 不是对象。");
        }

        return schema;
    }

    /// <summary>按类型元数据序列化 data，结果必须是 JSON 对象。</summary>
    public static ToolPayload Payload<T>(T data, JsonTypeInfo<T> typeInfo) where T : IToolData =>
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
}