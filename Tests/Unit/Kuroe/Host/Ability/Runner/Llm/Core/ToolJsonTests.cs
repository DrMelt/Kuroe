using System.Text.Json;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>工具函数的 JSON 承载：参数 Schema 的形态与实参文本的写出。</summary>
public sealed class ToolJsonTests
{
    private static readonly ToolJson Json = new();


    [Fact(DisplayName = "描述把字典值写成对象")]
    public void Describe_writes_dictionary_values_as_objects()
    {
        AIFunctionArguments arguments = new(new Dictionary<string, object?>
        {
            ["payload"] = new Dictionary<string, object?>
            {
                ["text"] = "完成",
                ["trigger"] = true,
            },
        });

        string text = Json.Describe(arguments);

        using JsonDocument rendered = JsonDocument.Parse(text);
        JsonElement payload = rendered.RootElement.GetProperty("payload");
        Assert.Equal("完成", payload.GetProperty("text").GetString());
        Assert.True(payload.GetProperty("trigger").GetBoolean());
    }

    [Fact(DisplayName = "描述原样写出 JSON 值其余写成文本")]
    public void Describe_writes_json_values_verbatim_and_other_values_as_text()
    {
        using JsonDocument document = JsonDocument.Parse("""["一", "二"]""");
        AIFunctionArguments arguments = new(new Dictionary<string, object?>
        {
            ["files"] = document.RootElement.Clone(),
            ["mode"] = true,
            ["note"] = "空",
        });

        string text = Json.Describe(arguments);

        Assert.Contains("空", text);
        using JsonDocument rendered = JsonDocument.Parse(text);
        Assert.Equal(
            ["一", "二"],
            rendered.RootElement.GetProperty("files").EnumerateArray().Select(item => item.GetString()));
        Assert.True(rendered.RootElement.GetProperty("mode").GetBoolean());
        Assert.Equal("空", rendered.RootElement.GetProperty("note").GetString());
    }
}
