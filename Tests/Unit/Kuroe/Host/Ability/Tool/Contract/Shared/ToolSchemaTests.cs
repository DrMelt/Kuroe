using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

/// <summary>schema 角色类型：输入原样承载，data 与返回 schema 各自校验自己的 JSON 形态。</summary>
public sealed class ToolSchemaTests
{
    private static readonly string[] TextRequired = ["text"];

    [Fact(DisplayName = "data schema 拒绝非对象 JSON")]
    public void Data_schema_rejects_non_object_json()
    {
        using JsonDocument document = JsonDocument.Parse("[]");

        Assert.Throws<InvalidOperationException>(() => ToolDataSchema.FromJson(document.RootElement));
    }

    [Fact(DisplayName = "返回 schema 从 data schema 生成成功与失败分支")]
    public void Return_schema_wraps_a_data_schema()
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
    public void Input_schema_carries_json_verbatim()
    {
        ToolInputSchema schema = ToolInputSchema.FromJson(
            """{"type":"object","properties":{"value":{"type":"string"}},"required":["value"],"additionalProperties":false}""");

        Assert.Equal("object", schema.Json.GetProperty("type").GetString());
        Assert.Equal("string", schema.Json.GetProperty("properties").GetProperty("value").GetProperty("type").GetString());
        Assert.Equal(["value"], schema.Json.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("object", ToolInputSchema.Empty.Json.GetProperty("type").GetString());
    }

    [Fact(DisplayName = "data schema 拒绝非 data 类型")]
    public void Data_schema_rejects_a_type_that_is_not_tool_data()
    {
        Assert.Throws<ArgumentException>(() => ToolDataSchema.FromType(NonDataJson.Default.NonData));
    }
}

/// <summary>不是工具数据的测试类型。</summary>
internal sealed record NonData(string Text);

/// <summary>非工具数据的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(NonData))]
internal partial class NonDataJson : JsonSerializerContext;
