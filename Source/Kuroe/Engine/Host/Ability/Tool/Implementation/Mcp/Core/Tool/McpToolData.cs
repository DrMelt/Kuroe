using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;

/// <summary>MCP 工具返回的 data：服务端内容块与可选的结构化内容。</summary>
/// <param name="Content">内容块，按协议默认形状序列化为 JSON 对象数组。</param>
/// <param name="StructuredContent">结构化内容，服务端未给出时为空。</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record McpToolData(
    [property: Description("服务端返回的内容块数组，每个元素保留协议的内容块形状。")]
    [property: ToolSchema("""{"type":"array","items":{"type":"object"}}""")]
    IReadOnlyList<JsonElement> Content,
    [property: Description("服务端返回的结构化内容，未给出时为空。")]
    [property: ToolSchema("""{"type":["object","null"]}""")]
    JsonElement? StructuredContent) : IToolData;
