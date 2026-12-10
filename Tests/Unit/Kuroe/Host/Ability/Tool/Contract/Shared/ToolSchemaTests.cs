using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

/// <summary>schema 角色类型：参数、输入、data 与返回 schema 各自校验自己的 JSON 形态。</summary>
public sealed class ToolSchemaTests
{
    private static readonly string[] TextRequired = ["text"];

    [Fact(DisplayName = "参数 schema 拒绝非对象 JSON")]
    public void Parameter_schema_rejects_non_object_json()
    {
        using JsonDocument document = JsonDocument.Parse("\"text\"");

        Assert.Throws<InvalidOperationException>(() => ToolParameterSchema.FromJson(document.RootElement));
    }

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

    [Fact(DisplayName = "data schema 拒绝非 data 类型")]
    public void Data_schema_rejects_a_type_that_is_not_tool_data()
    {
        Assert.Throws<ArgumentException>(() => ToolDataSchema.FromType(NonDataJson.Default.NonData));
    }

    [Fact(DisplayName = "输入 schema 按参数声明写出属性与必填")]
    public void Input_schema_declares_properties_and_required_entries()
    {
        ToolInputSchema schema = ToolInputSchema.Of(
        [
            ToolParameterFactory.Text(new ToolName("path"), "路径", required: true),
            ToolParameterFactory.Flag(new ToolName("dry"), "只预演", defaultFlag: false),
        ]);

        Assert.Equal("string", schema.Json.GetProperty("properties").GetProperty("path").GetProperty("type").GetString());
        Assert.Equal(["path"], schema.Json.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }
}

/// <summary>不是工具数据的测试类型。</summary>
internal sealed record NonData(string Text);

/// <summary>非工具数据的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(NonData))]
internal partial class NonDataJson : JsonSerializerContext;