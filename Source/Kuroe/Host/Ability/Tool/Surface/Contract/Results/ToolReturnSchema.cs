using System.Text.Encodings.Web;
using System.Text.Json;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Results;

/// <summary>工具返回 schema：统一成功与失败 envelope，data 由具体工具的 <see cref="ToolDataSchema"/> 给出。</summary>
public sealed class ToolReturnSchema : ToolSchema
{
    /// <summary>schema 写出配置：非 ASCII 字符不转义。</summary>
    private static readonly JsonWriterOptions Rendering = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private ToolReturnSchema(JsonElement json) : base(json)
    {
    }

    /// <summary>空数据对象的返回 schema，没有业务字段的工具使用。</summary>
    public static ToolReturnSchema Empty { get; } = Of(ToolDataSchema.Empty);

    /// <summary>按工具 data schema 生成完整的成功与失败返回 schema。</summary>
    /// <param name="dataSchema">成功时的 data 对象 schema。</param>
    public static ToolReturnSchema Of(ToolDataSchema dataSchema)
    {
        ArgumentNullException.ThrowIfNull(dataSchema);

        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, Rendering))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("anyOf");
            WriteSuccess(writer, dataSchema);
            WriteFailure(writer);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return new ToolReturnSchema(document.RootElement.Clone());
    }

    /// <summary>写出成功 envelope 的 schema。</summary>
    private static void WriteSuccess(Utf8JsonWriter writer, ToolDataSchema dataSchema)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "object");
        writer.WriteStartObject("properties");
        writer.WriteStartObject("ok");
        writer.WriteBoolean("const", true);
        writer.WriteEndObject();
        WriteElapsed(writer);
        writer.WritePropertyName("data");
        dataSchema.WriteTo(writer);
        writer.WriteEndObject();
        WriteRequired(writer, "ok", "elapsedSeconds", "data");
        writer.WriteBoolean("additionalProperties", false);
        writer.WriteEndObject();
    }

    /// <summary>写出失败 envelope 的 schema。</summary>
    private static void WriteFailure(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "object");
        writer.WriteStartObject("properties");
        writer.WriteStartObject("ok");
        writer.WriteBoolean("const", false);
        writer.WriteEndObject();
        WriteElapsed(writer);
        writer.WriteStartObject("errors");
        writer.WriteString("type", "array");
        writer.WriteNumber("minItems", 1);
        writer.WriteStartObject("items");
        writer.WriteString("type", "object");
        writer.WriteStartObject("properties");
        WriteStringField(writer, "code", "错误码");
        WriteStringField(writer, "message", "错误说明");
        writer.WriteEndObject();
        WriteRequired(writer, "code", "message");
        writer.WriteBoolean("additionalProperties", false);
        writer.WriteEndObject();
        writer.WriteEndObject();
        writer.WriteEndObject();
        WriteRequired(writer, "ok", "elapsedSeconds", "errors");
        writer.WriteBoolean("additionalProperties", false);
        writer.WriteEndObject();
    }

    /// <summary>写出耗时字段。</summary>
    private static void WriteElapsed(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("elapsedSeconds");
        writer.WriteString("type", "number");
        writer.WriteString("description", "工具调用体执行耗时，单位为秒。");
        writer.WriteEndObject();
    }

    /// <summary>写出一个字符串字段。</summary>
    private static void WriteStringField(Utf8JsonWriter writer, string name, string description)
    {
        writer.WriteStartObject(name);
        writer.WriteString("type", "string");
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }

    /// <summary>写出必填字段列表。</summary>
    private static void WriteRequired(Utf8JsonWriter writer, params string[] names)
    {
        writer.WriteStartArray("required");
        foreach (string name in names)
        {
            writer.WriteStringValue(name);
        }

        writer.WriteEndArray();
    }
}