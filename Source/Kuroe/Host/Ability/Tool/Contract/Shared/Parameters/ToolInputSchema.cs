using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>全部参数组成的对象 schema，随请求交给模型。</summary>
public sealed class ToolInputSchema : ToolSchema
{
    private ToolInputSchema(JsonElement json) : base(json)
    {
    }

    /// <summary>按参数声明生成对象 schema，必填参数写进 required。</summary>
    public static ToolInputSchema Of(IReadOnlyList<ToolParameter> parameters)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            foreach (ToolParameter parameter in parameters)
            {
                writer.WritePropertyName(parameter.Name.Value);
                parameter.WriteSchema(writer);
            }

            writer.WriteEndObject();
            if (parameters.Any(parameter => parameter.Required))
            {
                writer.WriteStartArray("required");
                foreach (ToolParameter parameter in parameters.Where(parameter => parameter.Required))
                {
                    writer.WriteStringValue(parameter.Name.Value);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return new ToolInputSchema(document.RootElement.Clone());
    }
}