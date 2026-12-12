using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Kuroe.Kernel.Serialization.Shared.Tests;

/// <summary>写侧 JSON 选项：非 ASCII 字符按原字符写出，来源约定保留。</summary>
public sealed class JsonWritingTests
{
    [Fact(DisplayName = "基础写侧选项保留非 ASCII 字符")]
    public void Create_keeps_non_ascii_characters()
    {
        JsonSerializerOptions options = JsonWriting.Create();

        string json = JsonSerializer.Serialize("中文", options);

        Assert.Equal("\"中文\"", json);
    }

    [Fact(DisplayName = "写侧选项保留来源的命名、缩进与空值省略")]
    public void For_keeps_the_source_conventions()
    {
        JsonSerializerOptions options = JsonWriting.For(SourceJson.Default.Options);
        JsonTypeInfo<Sample> info = (JsonTypeInfo<Sample>)options.GetTypeInfo(typeof(Sample));

        string json = JsonSerializer.Serialize(new Sample("内容", null), info);

        Assert.Contains("\"text\": \"内容\"", json);
        Assert.DoesNotContain("omitted", json);
        Assert.DoesNotContain("\\u", json);
    }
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