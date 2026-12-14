using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>测试用文本 data。</summary>
internal sealed record TestTextData(string Text) : IToolData;

/// <summary>测试文本 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TestTextData))]
internal sealed partial class TestTextJson : JsonSerializerContext;

/// <summary>测试 payload。</summary>
internal static class TestPayloads
{
    /// <summary>文本 payload。</summary>
    public static ToolPayload Text(string value) =>
        ToolDataJson.Payload(new TestTextData(value), TestTextJson.Default.TestTextData);
}