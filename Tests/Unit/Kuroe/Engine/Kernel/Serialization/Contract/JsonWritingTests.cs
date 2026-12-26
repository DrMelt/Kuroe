using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Kuroe.Kernel.Serialization.Contract.Tests;

/// <summary>写侧 JSON 选项：非 ASCII 字符按原字符写出，来源约定保留。</summary>
public sealed class JsonWritingTests
{
    [Fact(DisplayName = "基础写侧选项保留非 ASCII 字符")]
    public void CreateKeepsNonAsciiCharacters()
    {
        JsonSerializerOptions options = JsonWriting.Create();

        string json = JsonSerializer.Serialize("中文", options);

        Assert.Equal("\"中文\"", json);
    }

    [Fact(DisplayName = "写侧选项保留来源的命名、缩进与空值省略")]
    public void ForKeepsTheSourceConventions()
    {
        JsonSerializerOptions options = JsonWriting.For(SourceJson.Default.Options);
        JsonTypeInfo<Sample> info = (JsonTypeInfo<Sample>)options.GetTypeInfo(typeof(Sample));

        string json = JsonSerializer.Serialize(new Sample("内容", null), info);

        Assert.Contains("\"text\": \"内容\"", json);
        Assert.DoesNotContain("omitted", json);
        Assert.DoesNotContain("\\u", json);
    }

    [Fact(DisplayName = "按源生成上下文生成写侧选项")]
    public void ForContextKeepsTheSourceConventions()
    {
        JsonSerializerOptions options = JsonWriting.For(SourceJson.Default);
        JsonTypeInfo<Sample> info = (JsonTypeInfo<Sample>)options.GetTypeInfo(typeof(Sample));

        string json = JsonSerializer.Serialize(new Sample("内容", null), info);

        Assert.Contains("\"text\": \"内容\"", json);
        Assert.DoesNotContain("omitted", json);
        Assert.DoesNotContain("\\u", json);
    }

    [Fact(DisplayName = "源生成上下文未初始化时拒绝生成选项")]
    public void ForContextRejectsNullContext() =>
        Assert.Throws<InvalidOperationException>(() => JsonWriting.For((JsonSerializerContext?)null));
}

/// <summary>写侧选项的测试样例。</summary>
internal sealed record Sample(string Text, string? Omitted);

/// <summary>测试样例的源生成上下文。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Sample))]
internal sealed partial class SourceJson : JsonSerializerContext;