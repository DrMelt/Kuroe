using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>工具声明：定义承载路径、说明、输入 schema、返回 schema 与路径变量，路径的末段是函数名。</summary>
public sealed class ToolDefinitionTests
{
    [Fact(DisplayName = "工具定义暴露其声明")]
    public void ToolDefinitionExposesItsDeclaration()
    {
        ToolDefinition definition = new(new ToolPath("GetTime"), "取时间", ToolInputSchema.Empty)
        {
            ReturnSchema = TextSchema,
        };

        Assert.Equal(new ToolPath("GetTime"), definition.Path);
        Assert.Equal(new ToolName("GetTime"), definition.Path.Name);
        Assert.Equal("取时间", definition.Description);
        Assert.Equal("object", definition.InputSchema.Json.GetProperty("type").GetString());
        Assert.Same(TextSchema, definition.ReturnSchema);
    }

    [Fact(DisplayName = "按 data 类型元数据建立定义")]
    public void WithDataBuildsReturnSchemaFromTypeMetadata()
    {
        ToolDefinition definition = ToolDefinition.WithData(
            new ToolPath("Test"),
            "测试",
            ToolInputSchema.Empty,
            SampleJson.Default.SampleData);

        JsonElement data = definition.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");

        Assert.Equal("object", data.GetProperty("type").GetString());
        Assert.True(data.GetProperty("properties").TryGetProperty("text", out _));
    }

    [Fact(DisplayName = "按 data schema 建立定义")]
    public void WithDataBuildsReturnSchemaFromADataSchema()
    {
        ToolDefinition definition = ToolDefinition.WithData(
            new ToolPath("Test"),
            "测试",
            ToolInputSchema.Empty,
            ToolDataSchema.FromJson(JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new { text = new { type = "string" } },
                required = TextRequired,
                additionalProperties = false,
            })));

        JsonElement data = definition.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");

        Assert.Equal("object", data.GetProperty("type").GetString());
    }

    [Fact(DisplayName = "工具定义路径就是声明的身份")]
    public void ToolDefinitionPathIsTheDeclaredIdentity()
    {
        ToolDefinition grouped = new(new ToolPath("file/ReadFile"), "读文件", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        ToolDefinition regrouped = grouped with { Path = new ToolPath("source/ReadFile") };

        Assert.Equal(new ToolName("ReadFile"), grouped.Path.Name);
        Assert.Equal(new ToolPath("source/ReadFile"), regrouped.Path);
    }

    private static readonly string[] TextRequired = ["text"];

    private static readonly ToolReturnSchema TextSchema = ToolReturnSchema.Of(
        ToolDataSchema.FromJson(JsonSerializer.SerializeToElement(new
        {
            type = "object",
            properties = new { text = new { type = "string" } },
            required = TextRequired,
            additionalProperties = false,
        })));
}
