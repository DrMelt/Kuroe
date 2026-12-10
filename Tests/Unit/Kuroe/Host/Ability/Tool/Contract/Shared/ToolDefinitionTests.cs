using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

/// <summary>工具声明：定义承载路径、说明、参数、返回 schema 与调用体，路径的末段是函数名。</summary>
public sealed class ToolDefinitionTests
{
    [Fact(DisplayName = "工具定义暴露其声明")]
    public void ToolDefinition_exposes_its_declaration()
    {
        ToolDefinition definition = new(new ToolPath("GetTime"), "取时间", ToolInputSchema.Empty)
        {
            ReturnSchema = TextSchema,
        };
        ToolFunction function = definition.BindData(() => Text("现在"));

        Assert.Equal(new ToolPath("GetTime"), function.Definition.Path);
        Assert.Equal(new ToolName("GetTime"), function.Definition.Path.Name);
        Assert.Equal("取时间", function.Definition.Description);
        Assert.Equal("object", function.Definition.InputSchema.Json.GetProperty("type").GetString());
        Assert.Equal("现在", function.Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "按 data 类型元数据建立定义")]
    public void WithData_builds_return_schema_from_type_metadata()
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
    public void WithData_builds_return_schema_from_a_data_schema()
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
    public void ToolDefinition_path_is_the_declared_identity()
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

    private static ToolPayload Text(string value) => TestPayloads.Text(value);
}
