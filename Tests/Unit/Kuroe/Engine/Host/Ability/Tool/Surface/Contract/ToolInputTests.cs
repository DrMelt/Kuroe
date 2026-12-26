using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>类型化工具输入：输入 schema 与实参绑定使用同一份 JSON 类型元数据。</summary>
public sealed class ToolInputTests
{
    [Fact(DisplayName = "实参绑定按输入模型接收取值")]
    public void ToInputReadsTheTypedInputModel()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["flag"] = true,
            ["files"] = FileValues,
        });

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        Assert.False(result.IsError);
        Assert.Equal("值", result.Value.Text);
        Assert.True(result.Value.Flag);
        Assert.Equal(["一", "二"], result.Value.Files);
    }

    [Fact(DisplayName = "实参绑定拒绝缺失必填属性")]
    public void ToInputRejectsAMissingRequiredProperty()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>());

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        result.AssertErrorCode(ToolErrorCodes.Argument);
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

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("参数 text 要是字符串", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("收到 12", result.FirstError.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("System.", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "实参绑定从字符串读取整数")]
    public void ToInputReadsAnIntegerFromAString()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["count"] = "2",
        });

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact(DisplayName = "实参绑定把超出整数取值范围的整数说明为范围越界")]
    public void ToInputReportsAnOutOfRangeIntegerAsARangeError()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["count"] = 2147483648L,
        });

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("参数 count 超出整数取值范围", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("收到 2147483648", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "实参绑定拒绝非整数的数值取值")]
    public void ToInputRejectsANonIntegerNumber()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["count"] = "x",
        });

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("参数 count 要是整数", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("收到 x", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "实参绑定定位到列表中的非法项")]
    public void ToInputReportsTheOffendingListItem()
    {
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["files"] = new object?[] { "一", 3 },
        });

        ErrorOr<BindingSampleInput> result = arguments.ToInput(BindingSampleJson.Default.BindingSampleInput);

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("参数 files[1] 要是字符串", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("收到 3", result.FirstError.Description, StringComparison.Ordinal);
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
        Assert.Equal("integer", properties.GetProperty("count").GetProperty("type").GetString());
        Assert.Equal(["text"], schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }

    private static readonly string[] FileValues = ["一", "二"];
}

/// <summary>绑定测试的输入模型。</summary>
internal sealed record BindingSampleInput(
    [property: JsonRequired, Description("说明")] string Text,
    [property: Description("开关")]
    [property: ToolSchema("""{"type":"boolean","default":false}""")]
    bool Flag = false,
    [property: Description("文件")] IReadOnlyList<string>? Files = null,
    [property: Description("数量")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    int? Count = null) : IToolInput;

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
