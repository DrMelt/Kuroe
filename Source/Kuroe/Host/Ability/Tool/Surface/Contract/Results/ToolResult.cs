using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ErrorOr;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Results;

/// <summary>工具调用结果的 JSON 渲染：成功写 ok、elapsedSeconds 与 data，失败写 ok、elapsedSeconds 与 errors。</summary>
public static class ToolResult
{
    /// <summary>渲染工具调用结果。</summary>
    /// <param name="result">调用结果。</param>
    /// <param name="elapsed">调用体执行耗时，缺省为 0。</param>
    public static string Render(ErrorOr<ToolPayload> result, TimeSpan elapsed = default)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, new JsonWriterOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            writer.WriteStartObject();
            writer.WriteBoolean("ok", !result.IsError);
            writer.WriteNumber(
                "elapsedSeconds",
                Math.Round(elapsed.TotalSeconds, 2, MidpointRounding.AwayFromZero));
            if (result.IsError)
            {
                writer.WriteStartArray("errors");
                foreach (Error error in result.ErrorsOrEmptyList)
                {
                    writer.WriteStartObject();
                    writer.WriteString("code", error.Code);
                    writer.WriteString("message", error.Description);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }
            else
            {
                writer.WritePropertyName("data");
                result.Value.Data.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
