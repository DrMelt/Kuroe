using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>工具函数的 JSON 承载：参数 Schema 的形态与实参文本的写出。</summary>
public sealed class ToolJsonTests
{
    private static readonly ToolJson Json = new();

    [Fact(DisplayName = "模式声明文本参数与必填条目")]
    public void Schema_declares_text_parameters_and_required_entries()
    {
        JsonElement schema = Json.Schema(
        [
            ToolParameterFactory.Text(new ToolName("files"), "要处理的文件", required: true),
            ToolParameterFactory.Flag(new ToolName("dry"), "只预演", defaultFlag: false),
        ]).Json;

        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.Equal("string", schema.GetProperty("properties").GetProperty("files").GetProperty("type").GetString());
        Assert.Equal("要处理的文件", schema.GetProperty("properties").GetProperty("files").GetProperty("description").GetString());
        Assert.Equal("boolean", schema.GetProperty("properties").GetProperty("dry").GetProperty("type").GetString());
        Assert.False(schema.GetProperty("properties").GetProperty("dry").GetProperty("default").GetBoolean());
        Assert.Equal(["files"], schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact(DisplayName = "模式把列表参数声明为字符串数组")]
    public void Schema_declares_list_parameters_as_string_arrays()
    {
        JsonElement schema = Json.Schema([ToolParameterFactory.TextList(new ToolName("files"), "要处理的文件")]).Json;

        JsonElement parameter = schema.GetProperty("properties").GetProperty("files");
        Assert.Equal("array", parameter.GetProperty("type").GetString());
        Assert.Equal("string", parameter.GetProperty("items").GetProperty("type").GetString());
        Assert.False(schema.TryGetProperty("required", out _));
    }

    [Fact(DisplayName = "模式把路径参数作为文本")]
    public void Schema_treats_path_parameters_as_text()
    {
        ToolParameter[] parameters =
        [
            ToolParameterFactory.Text(new ToolName("path"), "文件路径", required: true),
            ToolParameterFactory.TextList(new ToolName("paths"), "文件路径列表"),
        ];

        JsonElement schema = Json.Schema(parameters).Json;

        JsonElement path = schema.GetProperty("properties").GetProperty("path");
        JsonElement paths = schema.GetProperty("properties").GetProperty("paths");
        Assert.Equal("string", path.GetProperty("type").GetString());
        Assert.Equal("array", paths.GetProperty("type").GetString());
        Assert.Equal("string", paths.GetProperty("items").GetProperty("type").GetString());
    }

    [Fact(DisplayName = "模式原样使用声明的参数模式")]
    public void Schema_uses_a_declared_parameter_schema_verbatim()
    {
        using JsonDocument document = JsonDocument.Parse(
            """{"type":"object","description":"声明的说明","properties":{"结论":{"type":"string"}},"required":["结论"],"additionalProperties":false}""");
        JsonElement schema = Json.Schema(
        [
            ToolParameterFactory.Schema(new ToolName("valuesJson"), "端口值", ToolParameterSchema.FromJson(document.RootElement.Clone()), required: true),
        ]).Json;

        Assert.Equal("object", schema.GetProperty("type").GetString());
        JsonElement parameter = schema.GetProperty("properties").GetProperty("valuesJson");
        Assert.Equal("object", parameter.GetProperty("type").GetString());
        Assert.Equal("声明的说明", parameter.GetProperty("description").GetString());
        Assert.Equal("string", parameter.GetProperty("properties").GetProperty("结论").GetProperty("type").GetString());
        Assert.Equal(["valuesJson"], schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
        Assert.False(parameter.GetProperty("additionalProperties").GetBoolean());
    }

    [Fact(DisplayName = "模式不合并参数说明")]
    public void Schema_does_not_merge_the_parameter_description()
    {
        using JsonDocument document = JsonDocument.Parse(
            """{"type":"object","properties":{}}""");
        JsonElement schema = Json.Schema(
        [
            ToolParameterFactory.Schema(new ToolName("payload"), "参数的说明", ToolParameterSchema.FromJson(document.RootElement.Clone())),
        ]).Json;

        JsonElement parameter = schema.GetProperty("properties").GetProperty("payload");
        Assert.False(parameter.TryGetProperty("description", out _));
    }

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