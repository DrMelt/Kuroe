using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Implementation.GitLab;

/// <summary>GitLab API 工具返回的数据：操作名、项目、状态码与响应 JSON。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GitLabToolData(
    [property: Description("GitLab 操作名。")] string Operation,
    [property: Description("GitLab 项目完整路径。")] string Project,
    [property: Description("GitLab API 状态码。")] int StatusCode,
    [property: Description("GitLab API 返回的 JSON 值。")]
    [property: ToolSchema("""{"type":["object","array","string","number","boolean","null"]}""")]
    JsonElement Response) : IToolData;

/// <summary>GitLab 工具 data 的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GitLabToolData))]
internal sealed partial class GitLabToolJson : JsonSerializerContext;
