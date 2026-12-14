using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Kuroe.Host.Ability.Tool.Surface.Contract.Arguments;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Results;

/// <summary>模型输入 schema。按输入模型的 JSON 类型元数据生成，或原样承载动态声明给出的 schema。</summary>
public sealed class ToolInputSchema : ToolSchema
{
    private ToolInputSchema(JsonElement json) : base(json)
    {
    }

    /// <summary>空输入 schema。</summary>
    public static ToolInputSchema Empty { get; } = CreateEmpty();

    /// <summary>按输入模型的 JSON 类型元数据生成输入 schema。</summary>
    public static ToolInputSchema FromType<T>(JsonTypeInfo<T> typeInfo) where T : IToolInput =>
        FromType((JsonTypeInfo)typeInfo);

    /// <summary>按输入模型的 JSON 类型元数据生成输入 schema，类型必须实现 <see cref="IToolInput"/>。</summary>
    public static ToolInputSchema FromType(JsonTypeInfo typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        if (!typeof(IToolInput).IsAssignableFrom(typeInfo.Type))
        {
            throw new ArgumentException($"工具输入 {typeInfo.Type.Name} 没有实现 IToolInput。", nameof(typeInfo));
        }

        JsonElement schema = ToolJsonSchema.Input(typeInfo);
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"工具输入 {typeInfo.Type.Name} 的 schema 不是对象。");
        }

        return new ToolInputSchema(schema);
    }

    /// <summary>原样承载输入 schema JSON。</summary>
    public static ToolInputSchema FromJson(JsonElement json) => new(json.Clone());

    /// <summary>原样承载输入 schema JSON 文本。</summary>
    public static ToolInputSchema FromJson(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        return new ToolInputSchema(document.RootElement.Clone());
    }

    /// <summary>建立空输入 schema。</summary>
    private static ToolInputSchema CreateEmpty()
    {
        using JsonDocument document = JsonDocument.Parse(
            """{"type":"object","properties":{}}""");

        return new ToolInputSchema(document.RootElement.Clone());
    }
}
