using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>schema 角色类型：输入原样承载，data 与返回 schema 各自校验自己的 JSON 形态。</summary>
public sealed class ToolSchemaTests
{
    private static readonly string[] TextRequired = ["text"];

    [Fact(DisplayName = "data schema 拒绝非对象 JSON")]
    public void DataSchemaRejectsNonObjectJson()
    {
        using JsonDocument document = JsonDocument.Parse("[]");

        Assert.Throws<InvalidOperationException>(() => ToolDataSchema.FromJson(document.RootElement));
    }

    [Fact(DisplayName = "返回 schema 从 data schema 生成成功与失败分支")]
    public void ReturnSchemaWrapsADataSchema()
    {
        ToolDataSchema data = ToolDataSchema.FromJson(JsonSerializer.SerializeToElement(new
        {
            type = "object",
            properties = new { text = new { type = "string" } },
            required = TextRequired,
            additionalProperties = false,
        }));

        ToolReturnSchema schema = ToolReturnSchema.Of(data);

        Assert.True(schema.Json.TryGetProperty("anyOf", out JsonElement branches));
        Assert.Equal(2, branches.GetArrayLength());
        Assert.Equal("object", branches[0].GetProperty("properties").GetProperty("data").GetProperty("type").GetString());
    }

    [Fact(DisplayName = "输入 schema 原样承载 JSON")]
    public void InputSchemaCarriesJsonVerbatim()
    {
        ToolInputSchema schema = ToolInputSchema.FromJson(
            """{"type":"object","properties":{"value":{"type":"string"}},"required":["value"],"additionalProperties":false}""");

        Assert.Equal("object", schema.Json.GetProperty("type").GetString());
        Assert.Equal("string", schema.Json.GetProperty("properties").GetProperty("value").GetProperty("type").GetString());
        Assert.Equal(["value"], schema.Json.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("object", ToolInputSchema.Empty.Json.GetProperty("type").GetString());
    }

    [Fact(DisplayName = "data schema 拒绝非 data 类型")]
    public void DataSchemaRejectsATypeThatIsNotToolData()
    {
        Assert.Throws<ArgumentException>(() => ToolDataSchema.FromType(NonDataJson.Default.NonData));
    }
}

/// <summary>不是工具数据的测试类型。</summary>
internal sealed record NonData(string Text);

/// <summary>非工具数据的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(NonData))]
internal sealed partial class NonDataJson : JsonSerializerContext;
