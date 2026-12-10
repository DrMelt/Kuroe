using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Results;

/// <summary>单个参数值的 schema。完整 schema 与 JSON 类型参数都从这里进入参数声明。</summary>
public sealed class ToolParameterSchema : ToolSchema
{
    private ToolParameterSchema(JsonElement json) : base(json)
    {
    }

    /// <summary>按 JSON 类型元数据生成参数 schema，可补充顶层说明。</summary>
    public static ToolParameterSchema FromType<T>(
        JsonTypeInfo<T> typeInfo,
        string? description = null) =>
        FromType((JsonTypeInfo)typeInfo, description);

    /// <summary>按 JSON 类型元数据生成参数 schema，可补充顶层说明。</summary>
    public static ToolParameterSchema FromType(
        JsonTypeInfo typeInfo,
        string? description = null) =>
        new(ObjectSchema(ToolJsonSchema.Of(typeInfo, description)));

    /// <summary>按完整 JSON schema 生成参数 schema，内容原样保留。</summary>
    public static ToolParameterSchema FromJson(JsonElement json) =>
        new(ObjectSchema(json.Clone()));

    /// <summary>参数 schema 必须是 JSON 对象。</summary>
    private static JsonElement ObjectSchema(JsonElement schema) =>
        schema.ValueKind == JsonValueKind.Object
            ? schema
            : throw new InvalidOperationException("参数 schema 必须是 JSON 对象。");
}