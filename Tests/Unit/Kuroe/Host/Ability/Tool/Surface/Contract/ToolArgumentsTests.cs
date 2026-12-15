using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>类型化工具输入：输入 schema 与实参绑定使用同一份 JSON 类型元数据。</summary>
public sealed class ToolDefinitionBindingTests
{
    [Fact(DisplayName = "绑定按输入模型接收实参")]
    public void BindDataReadsTheTypedInputModel()
    {
        BindingSampleInput? captured = null;
        ToolFunction function = Definition.BindData(BindingSampleJson.Default.BindingSampleInput, input =>
        {
            captured = input;

            return ToolPayload.Empty;
        });

        ErrorOr<ToolPayload> result = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["flag"] = true,
            ["files"] = values,
        }));

        Assert.False(result.IsError);
        BindingSampleInput input = Assert.IsType<BindingSampleInput>(captured);
        Assert.Equal("值", input.Text);
        Assert.True(input.Flag);
        Assert.Equal(["一", "二"], input.Files);
    }

    [Fact(DisplayName = "绑定拒绝缺失必填属性")]
    public void BindDataRejectsAMissingRequiredProperty()
    {
        ToolFunction function = Definition.BindData(BindingSampleJson.Default.BindingSampleInput, _ => ToolPayload.Empty);

        ErrorOr<ToolPayload> result = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        Assert.True(result.IsError);
        Assert.Contains("缺少参数 text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "实参绑定拒绝缺失必填属性")]
    public void ToInputRejectsAMissingRequiredProperty()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>());

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Argument, result.FirstError.Code);
        Assert.Contains("缺少参数 text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "实参绑定收集扩展数据")]
    public void ToInputCollectsExtensionData()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["known"] = "值",
            ["extra"] = new Dictionary<string, object?> { ["count"] = 2 },
        });

        ErrorOr<ExtensionSampleInput> result = arguments.ToInput(BindingSampleJson.Default.ExtensionSampleInput);

        Assert.False(result.IsError);
        Assert.Equal("值", result.Value.Known);
        Dictionary<string, JsonElement> extraValues =
            Assert.IsType<Dictionary<string, JsonElement>>(result.Value.Extra);
        Assert.True(extraValues.TryGetValue("extra", out JsonElement extra));
        Assert.Equal(2, extra.GetProperty("count").GetInt32());
    }

    [Fact(DisplayName = "实参绑定拒绝类型不匹配的取值")]
    public void ToInputRejectsAMismatchedPropertyType()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["text"] = 12,
        });

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Argument, result.FirstError.Code);
        Assert.Contains("参数不合法", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "输入 schema 由输入模型生成")]
    public void InputSchemaIsGeneratedFromTheInputModel()
    {
        JsonElement schema = ToolInputSchema.FromType(BindingSampleJson.Default.BindingSampleInput).Json;
        JsonElement properties = schema.GetProperty("properties");

        Assert.Equal("string", properties.GetProperty("text").GetProperty("type").GetString());
        Assert.Equal("boolean", properties.GetProperty("flag").GetProperty("type").GetString());
        Assert.False(properties.GetProperty("flag").GetProperty("default").GetBoolean());
        Assert.Equal("array", properties.GetProperty("files").GetProperty("type").GetString());
        Assert.Equal(["text"], schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }

    private static readonly ToolDefinition Definition = new(
        new ToolPath("Test"),
        "测试",
        ToolInputSchema.FromType(BindingSampleJson.Default.BindingSampleInput))
    {
        ReturnSchema = ToolReturnSchema.Empty,
    };
    private static readonly string[] values = ["一", "二"];
}

/// <summary>绑定测试的输入模型。</summary>
internal sealed record BindingSampleInput(
    [property: JsonRequired, Description("说明")] string Text,
    [property: Description("开关")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Flag = false,
    [property: Description("文件")] IReadOnlyList<string>? Files = null) : IToolInput;

/// <summary>扩展数据绑定测试的输入模型。</summary>
internal sealed class ExtensionSampleInput : IToolInput
{
    public string? Known { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>绑定测试输入的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(BindingSampleInput))]
[JsonSerializable(typeof(ExtensionSampleInput))]
internal sealed partial class BindingSampleJson : JsonSerializerContext;
