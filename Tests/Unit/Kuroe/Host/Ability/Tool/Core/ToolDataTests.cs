using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Tests;

/// <summary>类型化 data 的 schema 与 payload 来自同一份 JSON 类型元数据。</summary>
public sealed class ToolDataTests
{
    [Fact(DisplayName = "类型化 data 同时生成 schema 与 payload")]
    public void Typed_data_generates_schema_and_payload()
    {
        JsonElement schema = ToolDataJson.Schema(SampleJson.Default.SampleData);
        ToolPayload payload = ToolDataJson.Payload(
            new SampleData("值"),
            SampleJson.Default.SampleData);

        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.True(schema.GetProperty("properties").TryGetProperty("text", out JsonElement text));
        Assert.Equal("说明", text.GetProperty("description").GetString());
        Assert.True(schema.GetProperty("properties").TryGetProperty("summary", out _));
        Assert.DoesNotContain("summary", schema.GetProperty("required").EnumerateArray().Select(value => value.GetString()));
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal("值", payload.Data.GetProperty("text").GetString());
        Assert.False(payload.Data.TryGetProperty("summary", out _));
    }
}

/// <summary>测试数据。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record SampleData(
    [property: Description("说明")] string Text) : ToolData;

/// <summary>测试数据的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SampleData))]
internal partial class SampleJson : JsonSerializerContext;