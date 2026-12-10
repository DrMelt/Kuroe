using System.Text.Json;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Results;

/// <summary>JSON Schema 文档的共同承载。按角色派生为参数、输入、data 与返回 schema，原始 JSON 只在边界读取。</summary>
public abstract class ToolSchema
{
    private protected ToolSchema(JsonElement json) => Json = json;

    /// <summary>schema 的 JSON 内容。</summary>
    public JsonElement Json { get; }

    /// <summary>把 schema 写到 JSON 写入器。</summary>
    public void WriteTo(Utf8JsonWriter writer) => Json.WriteTo(writer);
}