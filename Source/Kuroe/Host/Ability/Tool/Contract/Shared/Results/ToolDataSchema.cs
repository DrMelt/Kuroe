using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Results;

/// <summary>工具成功结果中 data 对象的 schema。由 data 类型生成，或由多个 data schema 合并。</summary>
public sealed class ToolDataSchema : ToolSchema
{
    private ToolDataSchema(JsonElement json) : base(json)
    {
    }

    /// <summary>没有业务字段的 data schema。</summary>
    public static ToolDataSchema Empty { get; } = CreateEmpty();

    /// <summary>建立空数据 schema。</summary>
    private static ToolDataSchema CreateEmpty()
    {
        using JsonDocument document = JsonDocument.Parse(
            """{"type":"object","properties":{},"additionalProperties":false}""");

        return new ToolDataSchema(document.RootElement.Clone());
    }

    /// <summary>按 JSON 类型元数据生成 data schema，结果必须是 JSON 对象。</summary>
    public static ToolDataSchema FromType<T>(JsonTypeInfo<T> typeInfo) where T : IToolData =>
        FromType((JsonTypeInfo)typeInfo);

    /// <summary>按 JSON 类型元数据生成 data schema，类型必须实现 <see cref="IToolData"/>。</summary>
    public static ToolDataSchema FromType(JsonTypeInfo typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        if (!typeof(IToolData).IsAssignableFrom(typeInfo.Type))
        {
            throw new ArgumentException($"工具数据 {typeInfo.Type.Name} 没有实现 IToolData。", nameof(typeInfo));
        }

        JsonElement schema = ToolJsonSchema.Of(typeInfo);
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"工具数据 {typeInfo.Type.Name} 的 schema 不是对象。");
        }

        return new ToolDataSchema(schema);
    }

    /// <summary>按完整 JSON schema 生成 data schema，结果必须是 JSON 对象。</summary>
    public static ToolDataSchema FromJson(JsonElement json) =>
        json.ValueKind == JsonValueKind.Object
            ? new ToolDataSchema(json.Clone())
            : throw new InvalidOperationException("工具数据 schema 必须是 JSON 对象。");
}