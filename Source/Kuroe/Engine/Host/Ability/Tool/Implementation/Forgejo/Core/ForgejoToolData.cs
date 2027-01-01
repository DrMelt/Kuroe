using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Implementation.Forgejo;

/// <summary>Forgejo API 工具返回的数据：操作名、仓库、状态码与响应 JSON。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ForgejoToolData(
    [property: Description("Forgejo 操作名。")] string Operation,
    [property: Description("Forgejo 仓库完整名。")] string Repository,
    [property: Description("Forgejo API 状态码。")] int StatusCode,
    [property: Description("Forgejo API 返回的 JSON 值。")]
    [property: ToolSchema("""{"type":["object","array","string","number","boolean","null"]}""")]
    JsonElement Response) : IToolData;

/// <summary>Forgejo 工具 data 的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ForgejoToolData))]
internal sealed partial class ForgejoToolJson : JsonSerializerContext;
