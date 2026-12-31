using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Implementation.GitHub;

/// <summary>GitHub API 工具返回的数据：操作名、仓库、状态码与响应 JSON。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GitHubToolData(
    [property: Description("GitHub 操作名。")] string Operation,
    [property: Description("GitHub 仓库完整名。")] string Repository,
    [property: Description("GitHub API 状态码。")] int StatusCode,
    [property: Description("GitHub API 返回的 JSON 值。")]
    [property: ToolSchema("""{"type":["object","array","string","number","boolean","null"]}""")]
    JsonElement Response) : IToolData;

/// <summary>GitHub 工具 data 的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GitHubToolData))]
internal sealed partial class GitHubToolJson : JsonSerializerContext;
