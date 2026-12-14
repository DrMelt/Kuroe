using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Kuroe.Host.Ability.Runner.Llm.Tools;
using Kuroe.Host.Ability.Tool.Surface.Contract.Arguments;
using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 节点工具函数的 JSON 承载：一次调用的实参文本，由宿主在装配处注册。</summary>
public sealed class ToolJson : IToolJson
{
    /// <summary>调用参数的呈现方式：非 ASCII 字符不转义。</summary>
    private static readonly JsonWriterOptions Rendering = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>实参写成 JSON 文本。</summary>
    public string Describe(AIFunctionArguments arguments)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, Rendering))
        {
            writer.WriteStartObject();
            foreach ((string name, object? value) in arguments)
            {
                writer.WritePropertyName(name);
                ToolJsonText.WriteValue(writer, value);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
